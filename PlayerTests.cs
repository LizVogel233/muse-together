using Windows.Media.Control;

namespace MuseTogether;

static class PlayerTests
{
    public static async Task<string> CheckSpotify()
    {
        var players=new Players();
        await players.Read(Players.None);
        var session=players.Items.SingleOrDefault(s=>s.Name=="Spotify")?.Session??throw new Exception("No Spotify session");
        var choice=new Players.Choice(session,"Spotify");
        var track=await players.Read(choice);
        if(track?.Seconds is not double start || players.Range is not {} range || start<range.Start ||
            range.End-start<6 || range.End-range.Start<14 || string.IsNullOrEmpty(track.Title))
            throw new Exception($"No suitable seekable track. position={track?.Seconds} range={players.Range} hasTitle={!string.IsNullOrEmpty(track?.Title)} age={(DateTimeOffset.Now-session.GetTimelineProperties().LastUpdatedTime).TotalSeconds}");
        var target=start-range.Start>10?start-7:start+7;
        var watch=System.Diagnostics.Stopwatch.StartNew();
        bool Same()=>players.Current==session;
        double Original()=>start+(track.State=="播放中"?watch.Elapsed.TotalSeconds:0);
        double landed=0;
        if(!await SeekRange.Move(session,track,target,Same))throw new Exception("Seek refused");
        try
        {
            for(int i=0;i<8;i++)
            {
                await Task.Delay(180);
                var now=await players.Read(choice);
                if(now?.Title!=track.Title || now?.Artist!=track.Artist)throw new Exception("Track changed");
                landed=now.Seconds??-100;
                if(Math.Abs(landed-target)<2)break;
            }
        }
        finally
        {
            if(!await SeekRange.Move(session,track,Original(),Same))throw new Exception("Restore refused or session changed");
        }
        await Task.Delay(800);
        var after=await players.Read(choice);
        var error=Math.Abs((after?.Seconds??-100)-Original());
        if(error>2 || Math.Abs(landed-target)>2)throw new Exception($"Seek delta {landed-target:0.0}s, restore delta {error:0.0}s");
        return $"PASS Spotify seek ±7s, original timeline restored (difference {error:0.0}s)";
    }
}
