using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Whisper.net;

namespace MuseTogether;

// Only enabled during local transcription. Mix down and integrate each 16 kHz output interval.
sealed class VoiceBuffer
{
    const int Rate=16000;
    readonly float[] ring;
    readonly float[]? side;
    public VoiceBuffer(int mode=0)
    {
        ring=new float[Rate*(mode switch {1=>16,2=>20,_=>9})];
        if(mode==2)side=new float[ring.Length];
    }
    int head,length,rate,phase,added;
    double acc,contrast;
    long last;
    public int Generation {get;private set;}
    public void Clear()
    {
        lock(ring)
        {
            Array.Clear(ring);if(side!=null)Array.Clear(side);
            head=length=phase=added=0;last=0;acc=contrast=0;
            Generation++;
        }
    }
    public void Write(ReadOnlySpan<float> input,int sampleRate,int channels,long now)
    {
        if(sampleRate<=0||channels<1)return;
        lock(ring)
        {
            if(rate!=sampleRate || last!=0 && now-last>850)Clear();
            last=now;rate=sampleRate;
            for(int i=0;i+channels<=input.Length;i+=channels)
            {
                double mono=0;
                for(int ch=0;ch<channels;ch++)mono+=input[i+ch];
                mono/=channels;
                int left=Rate;
                while(left>0)
                {
                    int take=Math.Min(left,rate-phase);
                    if(side!=null && channels>=2)contrast+=(input[i]-input[i+1])*.5*take;
                    acc+=mono*take;phase+=take;left-=take;
                    if(phase==rate)
                    {
                        if(side!=null){side[head]=(float)(contrast/rate);contrast=0;}
                        ring[head]=(float)(acc/rate);
                        head=(head+1)%ring.Length;
                        length=Math.Min(ring.Length,length+1);
                        added=Math.Min(ring.Length,added+1);
                        phase=0;acc=0;
                    }
                }
            }
        }
    }
    public float[]? Take(long now,out int generation)=>Take(now,out generation,out _);
    public float[]? Take(long now,out int generation,out float[]? stereo)
    {
        lock(ring)
        {
            generation=Generation;stereo=null;
            if(now-last>1200 || added<Rate*5)return null;
            added=0;
            float[] block=new float[length];
            int start=(head+ring.Length-length)%ring.Length;
            double power=0,peak=0;
            for(int i=0;i<length;i++)
            {
                var v=block[i]=ring[(start+i)%ring.Length];
                power+=v*v;peak=Math.Max(peak,Math.Abs(v));
            }
            double recentPower=0;
            for(int i=length-Rate*4;i<length;i++)recentPower+=block[i]*block[i];
            if(power/length<0.0000008 || recentPower/(Rate*4)<0.0000008 || !double.IsFinite(peak)){Array.Clear(block);return null;}
            double gain=Math.Min(12,.9/peak);
            for(int i=0;i<length;i++)block[i]*=(float)gain;
            if(side!=null)
            {
                stereo=new float[length];
                for(int i=0;i<length;i++)stereo[i]=side[(start+i)%ring.Length]*(float)gain;
            }
            return block;
        }
    }
}

sealed class OfflineVoice : IDisposable
{
    const string Digest="AE85E4A935D7A567BD102FE55AFC16BB595BDB618E11B2FC7591BC08120411BB";
    public const string Model="ggml-small-q5_1.bin";
    readonly WhisperFactory factory;
    readonly WhisperProcessor processor;
    public string Backend {get;}
    static int preferred=-1;
    static void DetectDevice(Whisper.net.Logger.WhisperLogLevel _,string? message)
    {
        if(preferred>=0 || message==null || !message.Contains("ggml_vulkan:"))return;
        var match=Regex.Match(message,@"ggml_vulkan:\s*(\d+) = [^\r\n]+uma: 0\b");
        if(match.Success && int.TryParse(match.Groups[1].Value,out int index))preferred=index;
    }
    public OfflineVoice(string language,int mode=0,bool enhanced=false)
    {
        var modelPath=enhanced?VoiceModels.PathOnDisk:Path.Combine(AppContext.BaseDirectory,Model);
        using(var file=File.OpenRead(modelPath))
            if(Convert.ToHexString(SHA256.HashData(file))!=(enhanced?VoiceModels.Digest:Digest))
            {
                if(enhanced)VoiceModels.NeedsRepair=true;
                throw new InvalidDataException("模型校验失败");
            }
        using var devices=Whisper.net.Logger.LogProvider.AddLogger(DetectDevice);
        _=WhisperFactory.GetRuntimeInfo();
        bool gpu=mode!=0 && Whisper.net.LibraryLoader.RuntimeOptions.LoadedLibrary==Whisper.net.LibraryLoader.RuntimeLibrary.Vulkan;
        int device=Math.Max(0,preferred);
        WhisperFactory Load()=>WhisperFactory.FromPath(modelPath,new WhisperFactoryOptions{UseGpu=gpu,UseFlashAttention=gpu,GpuDevice=device});
        try
        {
            factory=Load();
            // Some drivers only enumerate devices on first model load.
            if(gpu && preferred>=0 && preferred!=device)
            {
                factory.Dispose();device=preferred;factory=Load();
            }
        }
        catch when(gpu){gpu=false;device=0;factory=Load();}
        Backend=gpu?"Vulkan "+device:"CPU";
        try
        {
            var builder=factory.CreateBuilder()
                .WithThreads(Math.Clamp(Environment.ProcessorCount/2,1,6))
                .WithNoContext().WithProbabilities().WithNoSpeechThreshold(.55f)
                .WithTemperature(0).WithTemperatureInc(0);
            // Re-detect on every audio window, including after a track boundary.
            // The reported language is an observation, never a prompt for the next song.
            if(language=="auto")builder.WithLanguageDetection();
            else builder.WithLanguage(language);
            if(mode==0)builder.WithAudioContextSize(640);
            processor=builder.Build();
        }
        catch{factory.Dispose();throw;}
    }
    internal static bool Useful(string text,float probability)
    {
        if(!float.IsFinite(probability) || probability<.55f || text.Count(char.IsLetterOrDigit)<2)return false;
        if(Regex.IsMatch(text,@"[订訂][阅閱]|[点點][赞讚]|明[镜鏡][与與]|[打抖][赏賞]支持|like and subscribe|subscribe to",RegexOptions.IgnoreCase))return false;
        if(Regex.IsMatch(text,@"^(?:\[.*\]|\(.*\)|【.*】|[♪♫\s]+)$|字幕|请订阅|感謝收看|谢谢观看|thanks for watching|amara\.org|(.{2,10})\1{3}",RegexOptions.IgnoreCase))return false;
        return true;
    }
    async Task<Heard?> Decode(float[] data,CancellationToken token)
    {
        var parts=new List<string>();
        string? language=null;
        double sum=0,end=0,seconds=data.Length/16000d;
        await foreach(var segment in processor.ProcessAsync(data,token))
        {
            var text=Track.Clean(segment.Text);
            if(segment.End.TotalSeconds<seconds-10 || segment.NoSpeechProbability>.65f ||
                !Useful(text,segment.Probability) || parts.Contains(text))continue;
            end=Math.Max(end,segment.End.TotalSeconds);
            language=segment.Language;
            sum+=segment.Probability;parts.Add(text);
        }
        return parts.Count==0?null:new Heard(Track.Clean(string.Join(" ",parts)),sum/parts.Count,Math.Max(0,seconds-end),language);
    }
    public async Task<Heard?> Recognize(float[] data,float[]? side,CancellationToken token)
    {
        int start=0;
        while(start<data.Length && Math.Abs(data[start])<.0001f)start++;
        if(start>8000)
        {
            if(start>=data.Length-800)return null;
            int cut=start-3200;
            var cropped=data[cut..];var stereo=side?[cut..];
            try{return await Recognize(cropped,stereo,token);}
            finally{Array.Clear(cropped);if(stereo!=null)Array.Clear(stereo);}
        }
        if(side==null)return await Decode(data,token);
        var center=VocalFilter.Extract(data,side);
        try
        {
            var first=await Decode(center,token);
            if(first?.Score>=.82)return first;
            token.ThrowIfCancellationRequested();
            var mix=await Decode(data,token);
            if(first==null)return mix;
            if(mix==null)return first;
            if(Heard.Key(first.Text)==Heard.Key(mix.Text))return first with {Score=Math.Max(.8,first.Score)};
            return first.Score>=mix.Score?first:mix;
        }
        finally{Array.Clear(center);}
    }
    public void Dispose(){processor.Dispose();factory.Dispose();}
}
