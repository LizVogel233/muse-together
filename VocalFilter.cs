using NAudio.Dsp;

namespace MuseTogether;

// Estimate the center in each frequency bin. The floor retains off-center voices.
// This runs only on the transcription copy, never on the output or the spectrum.
static class VocalFilter
{
    const int N=1024;
    static readonly float[] Window=Enumerable.Range(0,N).Select(i=>(float)Math.Sin(Math.PI*(i+.5)/N)).ToArray();
    public static float[] Extract(float[] mid,float[] side)
    {
        var output=new float[mid.Length];
        var c=new Complex[N];var s=new Complex[N];
        for(int start=-N/2;start<mid.Length;start+=N/2)
        {
            for(int i=0;i<N;i++)
            {
                int j=start+i;
                c[i]=s[i]=default;
                if(j<0||j>=mid.Length)continue;
                c[i].X=mid[j]*Window[i];s[i].X=side[j]*Window[i];
            }
            FastFourierTransform.FFT(true,10,c);
            FastFourierTransform.FFT(true,10,s);
            for(int i=0;i<N;i++)
            {
                float a=c[i].X*c[i].X+c[i].Y*c[i].Y,b=s[i].X*s[i].X+s[i].Y*s[i].Y;
                float hz=Math.Min(i,N-i)*16000f/N;
                float mask=(.20f+.80f*a/(a+3*b+1e-16f))*Math.Clamp((hz-45)/85,.1f,1f);
                c[i].X*=mask;c[i].Y*=mask;
            }
            FastFourierTransform.FFT(false,10,c);
            for(int i=Math.Max(0,-start);i<N && start+i<mid.Length;i++)output[start+i]+=c[i].X*Window[i];
        }
        Array.Clear(c);Array.Clear(s);
        return output;
    }
}

record Heard(string Text,double Score,double Lag=0,string? Language=null)
{
    public static string Key(string text)=>new string(text.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    // Only use text anchored in both windows. Do not supply guesses as model prompts.
    public Heard? NewWords(Heard? previous)
    {
        if(previous==null || previous.Language!=Language)return this;
        string old=Key(previous.Text),next=Key(Text);
        if(old==next || (next.Length>=3 && old.EndsWith(next,StringComparison.Ordinal)))return null;
        for(int length=Math.Min(old.Length,next.Length-1);length>=3;length--)
        {
            var prefix=next.AsSpan(0,length);
            var tail=old.AsSpan(old.Length-length);
            if(!prefix.SequenceEqual(tail))
            {
                if(length<7)continue;
                int diff=0;
                for(int i=0;i<length;i++)if(prefix[i]!=tail[i])diff++;
                if(diff!=1)continue;
            }
            int offset=0;
            while(length>0 && offset<Text.Length)if(char.IsLetterOrDigit(Text[offset++]))length--;
            while(offset<Text.Length && !char.IsLetterOrDigit(Text[offset]))offset++;
            return offset<Text.Length?this with {Text=Text[offset..]}:null;
        }
        return this;
    }
}
