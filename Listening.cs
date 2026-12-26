using NAudio.CoreAudioApi;
using NAudio.Wave;
using Windows.Media.Control;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace MuseTogether;

record Track(string App, string Title, string Artist, string State, double? Seconds, double? Duration)
{
    public static string Time(double? seconds) => seconds is double t ? $"{(int)t/60:00}:{(int)t%60:00}" : "--:--";
    public static string Clean(string? text) => new string((text ?? "").Where(c => !char.IsControl(c)).Take(180).ToArray()).Trim();
}

class Players
{
    public record Choice(Session? Session, string Name)
    {
        public override string ToString()
        {
            int suffix=Name.LastIndexOf(" · ",StringComparison.Ordinal);
            return suffix>0?Texts.Get(Name[..suffix])+Name[suffix..]:Texts.Get(Name);
        }
    }
    public static readonly Choice Auto = new(null, "自动跟随播放");
    public static readonly Choice None = new(null, "不读取媒体信息");
    GlobalSystemMediaTransportControlsSessionManager? manager;
    public Session? Current;
    public SeekRange? Range { get; private set; }
    public Windows.Storage.Streams.IRandomAccessStreamReference? Thumbnail { get; private set; }
    public List<Choice> Items = [Auto, None];
    public static string Friendly(string source)
    {
        foreach (var (id, label) in new[] {
            ("cloudmusic","网易云音乐"),("netease","网易云音乐"),("qqmusic","QQ 音乐"),
            ("kugou","酷狗音乐"),("kuwo","酷我音乐"),("spotify","Spotify"),
            ("applemusic","Apple Music"),("chrome","Chrome"),("msedge","Edge"),
            ("firefox","Firefox"),("vlc","VLC"),("bilibili","哔哩哔哩"),("zunemusic","媒体播放器") })
            if(source.Contains(id,StringComparison.OrdinalIgnoreCase)) return label;
        return Track.Clean(source.Split('!')[0]);
    }
    public async Task<Track?> Read(Choice choice)
    {
        Thumbnail=null;
        manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        var sessions = manager.GetSessions().ToList();
        // Keep the same session identity when several tabs have the same app id.
        Items = [Auto, None];
        foreach(var s in sessions)
        {
            var name = Friendly(s.SourceAppUserModelId);
            int number = sessions.TakeWhile(x => x != s).Count(x => Friendly(x.SourceAppUserModelId) == name);
            Items.Add(new(s, name + (number == 0 ? "" : $" · {number+1}")));
        }
        if(choice == None) return null;
        if(choice!=Auto && choice.Session==null)
        {
            var match=Items.FirstOrDefault(item=>item.Session!=null && item.Name==choice.Name);
            if(match==null)return null;
            choice=match;
        }
        var active = manager.GetCurrentSession();
        var selected = choice == Auto ?
            (active?.GetPlaybackInfo()?.PlaybackStatus == Status.Playing ? active :
                sessions.FirstOrDefault(x => x.GetPlaybackInfo()?.PlaybackStatus == Status.Playing) ?? active)
            : sessions.FirstOrDefault(s => s == choice.Session);
        if(selected == null) return null;
        var prop = await selected.TryGetMediaPropertiesAsync();
        var info = selected.GetPlaybackInfo();
        var line = selected.GetTimelineProperties();
        bool playing = info.PlaybackStatus == Status.Playing;
        double? duration = line.EndTime.TotalSeconds > 0 ? line.EndTime.TotalSeconds : null;
        double? at = duration == null && line.Position.TotalSeconds <= 0 ? null : line.Position.TotalSeconds;
        double delta = (DateTimeOffset.Now - line.LastUpdatedTime).TotalSeconds;
        if(playing && delta is > 0 and < 86400) at += delta * (info.PlaybackRate ?? 1);
        if(at.HasValue) at = Math.Clamp(at.Value,0,duration??double.MaxValue);
        Current = selected;
        Range=SeekRange.From(info.Controls.IsPlaybackPositionEnabled,duration,line.MinSeekTime.TotalSeconds,line.MaxSeekTime.TotalSeconds);
        Thumbnail=prop?.Thumbnail;
        return new(Friendly(selected.SourceAppUserModelId),Track.Clean(prop?.Title),Track.Clean(prop?.Artist),
            playing ? "播放中" : info.PlaybackStatus == Status.Paused ? "已暂停" : "未播放",at,duration);
    }
}

record SoundInfo(double LevelDb, int BassPercent, int MidPercent, int HighPercent, string Change,
    int? PulseBpm, double?[] LastTenSecondsDb);
class Analyzer
{
    readonly object gate = new();
    readonly Queue<(long Time,double Power,double Low,double Mid,double High)> history = new();
    double low, wide, power, bass, mid, high;
    int count;
    long previous;
    public void Reset()
    {
        lock(gate) {history.Clear();low=wide=power=bass=mid=high=count=0;}
    }
    public void Feed(ReadOnlySpan<float> samples, int rate, int channels, long now)
    {
        // First-order crossovers near 200 Hz and 3 kHz. Only aggregate energy is retained.
        double a = 1-Math.Exp(-2*Math.PI*200/rate), b = 1-Math.Exp(-2*Math.PI*3000/rate);
        lock(gate)
        {
            if(now-previous>750)Reset();
            previous=now;
            for(int i=0; i+channels<=samples.Length; i+=channels)
            {
                double x=0;
                for(int c=0;c<channels;c++) x+=samples[i+c];
                x/=channels;
                low+=a*(x-low); wide+=b*(x-wide);
                power+=x*x; bass+=low*low; mid+=(wide-low)*(wide-low); high+=(x-wide)*(x-wide);
                if(++count>=rate/50)
                {
                    long end=now-1000L*(samples.Length-i-channels)/(channels*rate);
                    history.Enqueue((end,power/count,bass/count,mid/count,high/count));
                    power=bass=mid=high=count=0;
                    while(history.Count>500 || history.Peek().Time<now-10000) history.Dequeue();
                }
            }
        }
    }
    // Correlate increases in short-term energy. A rhythmic subdivision can be mistaken for the beat.
    static int? Pulse(double[] levels)
    {
        if(levels.Length<300)return null;
        double[] onset=new double[levels.Length];
        for(int i=1;i<levels.Length;i++)
            onset[i]=Math.Max(0,Math.Sqrt(levels[i])-Math.Sqrt(levels[i-1]));
        double avg=onset.Average();
        if(avg<0.00005 || onset.Count(x=>x>avg*2)<6)return null;
        double best=.38; int? result=null;
        for(int lag=17;lag<=50;lag++)
        {
            double xy=0,xx=0,yy=0;
            for(int i=lag;i<onset.Length;i++)
            {
                double x=onset[i]-avg,y=onset[i-lag]-avg;
                xy+=x*y;xx+=x*x;yy+=y*y;
            }
            double score=xy/Math.Sqrt(xx*yy+1e-20);
            if(score>best){best=score;result=(int)Math.Round(3000d/lag);}
        }
        return result;
    }
    public SoundInfo? Snapshot(long now)
    {
        lock(gate)
        {
            var recent = history.Where(x=>x.Time>now-1500).ToArray();
            if(recent.Length==0 || recent[^1].Time<now-750) return null;
            double p=recent.Average(x=>x.Power);
            if(p < 1e-8) return null;
            double sum=recent.Sum(x=>x.Low+x.Mid+x.High);
            var old=history.Where(x=>x.Time>now-9500 && x.Time<=now-2500).ToArray();
            double change=old.Length<75 ? 0 : 10*Math.Log10(p/(old.Average(x=>x.Power)+1e-12));
            var trail=new double?[10];
            foreach(var bin in history.Where(x=>x.Time>now-10000 && x.Time<=now).GroupBy(x=>(int)((now-x.Time)/1000)))
                trail[9-bin.Key]=Math.Round(10*Math.Log10(Math.Max(1e-8,bin.Average(x=>x.Power))),1);
            int l=(int)Math.Round(100*recent.Sum(x=>x.Low)/sum);
            int m=(int)Math.Round(100*recent.Sum(x=>x.Mid)/sum);
            return new(Math.Round(10*Math.Log10(p),1),l,m,100-l-m,
                old.Length<75 ? "正在观察" : change>5 ? "声音明显变强" : change< -5 ? "声音明显变弱" : "音量较平稳",
                Pulse(history.Select(x=>x.Power).ToArray()),trail);
        }
    }
}
sealed class OutputMeter : IDisposable
{
    readonly WasapiLoopbackCapture input = new();
    public readonly Analyzer Analyzer = new();
    public readonly Spectrum Analysis = new();
    public volatile VoiceBuffer? Voice;
    public volatile bool Ended;
    public void Start()
    {
        var f=input.WaveFormat;
        if(f.BitsPerSample!=32 || (f.Encoding!=WaveFormatEncoding.IeeeFloat &&
            (f is not WaveFormatExtensible ex || ex.SubFormat!=new Guid("00000003-0000-0010-8000-00aa00389b71"))))
            throw new NotSupportedException("当前输出设备未使用 32 位浮点混音。");
        input.DataAvailable+=(_,e)=>
        {
            var samples=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,float>(e.Buffer.AsSpan(0,e.BytesRecorded));
            long now=Environment.TickCount64;
            Analyzer.Feed(samples,f.SampleRate,f.Channels,now);
            Analysis.Feed(samples,f.SampleRate,f.Channels,now);
            Voice?.Write(samples,f.SampleRate,f.Channels,now);
        };
        input.RecordingStopped+=(_,_)=>Ended=true;
        input.StartRecording();
    }
    public void Dispose()=>input.Dispose();
}
