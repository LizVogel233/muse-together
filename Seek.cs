using System.Windows;
using System.Windows.Input;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

namespace MuseTogether;

internal record SeekRange(double Duration,double Start,double End)
{
    public static SeekRange? From(bool enabled,double? duration,double min,double max)
    {
        if(!enabled || duration is not >0 || !double.IsFinite(duration.Value))return null;
        double low=Math.Max(0,min),high=max>0?Math.Min(max,duration.Value):duration.Value;
        return high>low?new(duration.Value,low,high):null;
    }
    public double At(double x,double width)=>Math.Clamp(x/Math.Max(1,width)*Duration,Start,End);

    public static async Task<bool> Move(Session session,Track expected,double to,Func<bool> stillCurrent)
    {
        var meta=await session.TryGetMediaPropertiesAsync();
        if(Track.Clean(meta?.Title)!=expected.Title || Track.Clean(meta?.Artist)!=expected.Artist)return false;
        var line=session.GetTimelineProperties();
        var range=From(session.GetPlaybackInfo().Controls.IsPlaybackPositionEnabled,line.EndTime.TotalSeconds,
            line.MinSeekTime.TotalSeconds,line.MaxSeekTime.TotalSeconds);
        if(range==null || range.Duration!=expected.Duration || !stillCurrent())return false;
        return await session.TryChangePlaybackPositionAsync(TimeSpan.FromSeconds(Math.Clamp(to,range.Start,range.End)).Ticks);
    }
}

public partial class MainWindow
{
    record Drag(Session Session,Track Song,SeekRange Range);
    Drag? drag;
    bool seeking;
    double previewPosition;
    long seekDeadline;
    bool CanSeek=>track?.Duration is >0 && players.Range!=null && players.Current!=null && !seeking;
    void DrawPosition(double? position)
    {
        Clock.Text=Track.Time(position)+"   /   "+Track.Time(track?.Duration);
        Progress.Value=track?.Duration is >0?Math.Clamp((position??0)/track.Duration.Value,0,1):0;
        PlaceSeekThumb();
    }
    void PlaceSeekThumb(object? sender=null,SizeChangedEventArgs? e=null)
    {
        double width=SeekBar.ActualWidth;
        SeekThumb.Margin=new Thickness(Math.Clamp(width*Progress.Value-6.5,0,Math.Max(0,width-13)),0,0,0);
    }
    void UpdatePosition()
    {
        if(drag!=null && (!CanSeek || drag.Session!=players.Current))CancelDrag();
        SeekBar.Cursor=CanSeek?Cursors.Hand:Cursors.Arrow;
        SeekBar.ToolTip=!CanSeek && track!=null && !seeking?L("该播放器不支持此操作。"):null;
        if(drag!=null)return;
        if(!CanSeek)HideSeek();
        if(track==null || Environment.TickCount64>=seekDeadline || Math.Abs((track.Seconds??0)-previewPosition)<1.5)
        {
            seekDeadline=0;
            DrawPosition(track?.Seconds);
        }
    }
    void PreviewAt(double x)
    {
        if(CanSeek)RenderSeekPreview(drag?.Range??players.Range!,x);
    }
    internal void RenderSeekPreview(SeekRange range,double x)
    {
        PlaceSeekThumb();
        var width=SeekBar.ActualWidth;
        double time=range.At(x,width);
        SeekTime.Text=Track.Time(time);
        SeekTip.Margin=new Thickness(0);
        SeekTip.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double size=SeekTip.DesiredSize.Width;
        SeekTip.Margin=new Thickness(Math.Clamp(x-size/2,0,Math.Max(0,width-size)),0,0,0);
        SeekTip.Visibility=SeekThumb.Visibility=Visibility.Visible;
        if(drag!=null){previewPosition=time;DrawPosition(time);}
    }
    void SeekStart(object sender,MouseButtonEventArgs e)
    {
        if(!CanSeek || !SeekBar.CaptureMouse())return;
        drag=new(players.Current!,track!,players.Range!);
        PreviewAt(e.GetPosition(SeekBar).X);
        e.Handled=true;
    }
    void SeekMove(object sender,MouseEventArgs e)=>PreviewAt(e.GetPosition(SeekBar).X);
    void HideSeek()=>SeekTip.Visibility=SeekThumb.Visibility=Visibility.Hidden;
    void SeekLeave(object sender,MouseEventArgs e){if(drag==null)HideSeek();}
    void SeekLost(object sender,MouseEventArgs e){if(drag!=null){CancelDrag();UpdatePosition();}}
    void CancelDrag()
    {
        drag=null;seekDeadline=0;HideSeek();
        if(SeekBar.IsMouseCaptured)SeekBar.ReleaseMouseCapture();
    }
    async void SeekEnd(object sender,MouseButtonEventArgs e)
    {
        if(drag is not {} action)return;
        e.Handled=true;
        PreviewAt(e.GetPosition(SeekBar).X);
        CancelDrag();
        bool Active()=>!done && action.Session==players.Current && track is {} t &&
            (t.App,t.Title,t.Artist,t.Duration)==(action.Song.App,action.Song.Title,action.Song.Artist,action.Song.Duration);
        if(!Active()){UpdatePosition();return;}
        seeking=true;
        var target=previewPosition;
        seekDeadline=Environment.TickCount64+2200;
        try
        {
            bool ok=await SeekRange.Move(action.Session,action.Song,target,Active).WaitAsync(TimeSpan.FromSeconds(4));
            if(!Active())return;
            if(ok)
            {
                ResetSpeech();ResetSpectrum();trail.Clear();
                if(target<5)trackSince=DateTimeOffset.Now;
                RefreshFeed();
            }
            else {seekDeadline=0;Status.Text=L("该播放器不支持此操作。");}
        }
        catch {seekDeadline=0;Status.Text=L("播放会话已变化。");}
        finally {seeking=false;lastMedia=0;UpdatePosition();}
    }
}
