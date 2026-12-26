using NAudio.Dsp;

namespace MuseTogether;

record SpectrumColumn(double Level,double Brightness,double? Pitch,byte[] Bands);
record SpectrumWindow(SpectrumColumn[] Columns,string Summary);

// 50 ms hop, 12 seconds of spectral magnitudes. No PCM history beyond the FFT window.
sealed class Spectrum
{
    const int N=4096;
    public const int Rows=144, Width=240;
    public const double Low=55, High=12000;
    readonly float[] pcm=new float[N];
    readonly Complex[] work=new Complex[N];
    static readonly float[] Hann=Enumerable.Range(0,N).Select(i=>(float)(.5-.5*Math.Cos(2*Math.PI*i/(N-1)))).ToArray();
    static readonly double[] Frequencies=Enumerable.Range(0,Rows).Select(i=>Low*Math.Pow(High/Low,i/(Rows-1.0))).ToArray();
    readonly Queue<SpectrumColumn> columns=new();
    int pos,fill,hop,sampleRate;
    long last;
    public static double HeightAt(double hz)=>Math.Log(hz/Low)/Math.Log(High/Low);

    public void Reset()
    {
        lock(columns)
        {
            columns.Clear();Array.Clear(pcm);Array.Clear(work);pos=fill=hop=0;last=0;
        }
    }
    public void Feed(ReadOnlySpan<float> data,int rate,int channels,long time)
    {
        lock(columns)
        {
            if(time-last>750 || sampleRate!=rate)Reset();
            last=time;sampleRate=rate;
            for(int i=0;i+channels<=data.Length;i+=channels)
            {
                double x=0;
                for(int k=0;k<channels;k++)x+=data[i+k];
                pcm[pos]=(float)(x/channels);
                pos=(pos+1)%N;
                fill=Math.Min(N,fill+1);
                if(++hop>=rate/20)
                {
                    hop=0;
                    if(fill<N)continue;
                    columns.Enqueue(Analyze());
                    if(columns.Count>Width)columns.Dequeue();
                }
            }
        }
    }
    SpectrumColumn Analyze()
    {
        double power=0;
        for(int i=0;i<N;i++)
        {
            float v=pcm[(pos+i)%N];power+=v*v;
            work[i].X=v*Hann[i];work[i].Y=0;
        }
        var bands=new byte[Rows];
        if(power/N<1e-8)return new(-80,0,null,bands);
        double hz=sampleRate/(double)N,weighted=0,sum=0;
        FastFourierTransform.FFT(true,12,work);
        for(int i=0;i<N;i++)
        {
            float p=work[i].X*work[i].X+work[i].Y*work[i].Y;
            work[i].X=p;work[i].Y=0;
            if(i*hz>=Low && i*hz<=High && i<N/2){sum+=p;weighted+=i*hz*p;}
        }
        for(int row=0;row<Rows;row++)
        {
            double center=Frequencies[row]/hz;
            if(center>=N/2)break;
            int start=Math.Max(1,(int)Math.Round(row==0?center:(center+Frequencies[row-1]/hz)/2));
            int end=Math.Min(N/2,Math.Max(start+1,(int)Math.Round(row==Rows-1?center:(center+Frequencies[row+1]/hz)/2)));
            double peak=0;
            for(int bin=start;bin<end;bin++)peak=Math.Max(peak,work[bin].X);
            // Forward FFT is scaled by 1/N. Compensate for half-spectrum and Hann coherent gain.
            double db=10*Math.Log10(16*peak+1e-12);
            bands[row]=(byte)Math.Clamp((db+85)*255/75,0,255);
        }
        // The first strong autocorrelation peak gives a pitch hint only for periodic, dominant sources.
        FastFourierTransform.FFT(false,12,work);
        double? pitch=null;
        int min=Math.Max(2,sampleRate/1000),max=Math.Min(N/4,sampleRate/65);
        for(int k=min;k<=max;k++)
        {
            double l=work[k-1].X,m=work[k].X,r=work[k+1].X;
            if(m<work[0].X*.76 || m<=l || m<=r)continue;
            pitch=sampleRate/(k+.5*(l-r)/(l-2*m+r));break;
        }
        return new(10*Math.Log10(power/N),weighted/Math.Max(1e-18,sum),pitch,bands);
    }
    public SpectrumWindow? Snapshot(long now)
    {
        SpectrumColumn[] copy;
        lock(columns)
        {
            if(columns.Count==0 || now-last>750)return null;
            copy=columns.ToArray();
        }
        var recent=copy.TakeLast(30).Where(c=>c.Level> -75).ToArray();
        if(recent.Length==0)return null;
        var earlier=copy.SkipLast(40).TakeLast(80).Where(c=>c.Level> -75).ToArray();
        double bright=recent.Average(x=>x.Brightness);
        var summary=new List<string>();
        if(earlier.Length>=20 && recent.Length>=10)
        {
            var ratio=(bright+10)/(earlier.Average(c=>c.Brightness)+10);
            var gain=recent.Average(c=>c.Level)-earlier.Average(c=>c.Level);
            summary.Add(Texts.Get(ratio>1.4?"能量往高频移动":ratio<.71?"能量往低频移动":"频谱重心较稳"));
            if(Math.Abs(gain)>4)summary.Add(Texts.Get(gain>0?"声音明显变强":"声音明显变弱"));
        }
        summary.Add($"{Texts.Get("频谱重心")} ≈ {bright:0} Hz");
        var hints=recent.Where(x=>x.Pitch!=null).Select(x=>x.Pitch!.Value).Order().ToArray();
        if(hints.Length>=Math.Max(5,recent.Length*.5) && hints[hints.Length*3/4]<1.3*hints[hints.Length/4])
            summary.Add($"{Texts.Get("周期成分，可能来自伴奏")} ≈ {hints[hints.Length/2]:0} Hz");
        return new(copy,string.Join(" · ",summary));
    }
}
