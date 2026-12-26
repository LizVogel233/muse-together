namespace MuseTogether;

// One aggregate per second. Only the current track, never samples or speech.
sealed class ListeningTrail
{
    readonly Queue<(long At,SoundInfo Sample)> points=new();
    public void Clear()=>points.Clear();
    public string? Update(long now,SoundInfo? sample)
    {
        while(points.Count>0 && now-points.Peek().At>=60000)points.Dequeue();
        if(sample==null)return null;
        if(points.Count>0&&now-points.Last().At>3500)Clear();
        if(points.Count==0||now-points.Last().At>=950)points.Enqueue((now,sample));
        if(points.Count<5)return null;
        var sections=points.GroupBy(p=>(now-p.At)/10000).Where(g=>g.Count()>=3).Select(g=>
        {
            string age=g.Key==0?Texts.Get("最近"):Texts.Format("{0} 秒前",$"{g.Key*10}–{g.Key*10+10}");
            return (Age:age,Db:g.Average(p=>p.Sample.LevelDb),Low:g.Average(p=>p.Sample.BassPercent),
                High:g.Average(p=>p.Sample.HighPercent));
        }).ToArray();
        if(sections.Length==0)return null;
        var result=new List<string>();
        for(int i=0;i<sections.Length;i++)
        {
            var part=sections[i];
            var delta=i==0?0:part.Db-sections[i-1].Db;
            var low=i==0?0:part.Low-sections[i-1].Low;
            var high=i==0?0:part.High-sections[i-1].High;
            var changes=new List<string>();
            if(delta>3)changes.Add(Texts.Get("声音明显变强"));else if(delta< -3)changes.Add(Texts.Get("声音明显变弱"));
            if(low>10)changes.Add(Texts.Get("低频更厚"));else if(low< -10)changes.Add(Texts.Get("低频收住"));
            if(high>5)changes.Add(Texts.Get("高频更亮"));else if(high< -5)changes.Add(Texts.Get("高频减弱"));
            if(i>0&&changes.Count==0)continue;
            result.Add(part.Age+" "+string.Join(", ",changes)+$" ({part.Db:0} dBFS)");
        }
        return Texts.Format("近 {0} 秒混音变化，按时间顺序",Math.Ceiling((now-points.Peek().At)/1000d))+" · "+string.Join(" → ",result);
    }
}
