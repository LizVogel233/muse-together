using System.Windows;
using System.Windows.Media.Animation;

namespace MuseTogether;

public partial class MainWindow
{
    SpectrumChart? chart;
    long chartAt;
    bool nod;

    void ClearChart()
    {
        chart=null;chartAt=0;
        SpectrumPreview.Source=null;
        Waiting.Visibility=Visibility.Visible;
    }
    void ResetSpectrum()
    {
        trail.Clear();audio?.Analyzer.Reset();
        audio?.Analysis.Reset();
        ClearChart();
        if(audio==null)
        {
            ShareSpectrum.IsChecked=false;
            ShowChart(false);
        }
    }
    void ShowChart(bool show)
    {
        ChartLayer.Visibility=show?Visibility.Visible:Visibility.Collapsed;
        ChartButton.Content=show?L("返回播放"):L("查看频谱");
    }
    void ChartClick(object sender,RoutedEventArgs e)
    {
        if(audio==null)
        {
            Status.Text=L("先打开右侧的「分析系统声音」，再来查看频谱吧。");
            Audio.Focus();
            return;
        }
        ShowChart(ChartLayer.Visibility!=Visibility.Visible);
        UpdateSpectrum(Environment.TickCount64);
    }
    void SpectrumClick(object sender,RoutedEventArgs e)
    {
        if(ShareSpectrum.IsChecked==true && audio==null){Audio.IsChecked=true;AudioClick(sender,e);}
        if(audio==null){ShareSpectrum.IsChecked=false;return;}
        Status.Text=ShareSpectrum.IsChecked==true?L("桌面共享时会更新最近 12 秒的系统混音频谱图。"):L("频谱已切回本机预览。");
        UpdateSpectrum(Environment.TickCount64);
        RefreshFeed();
    }
    void UpdateSpectrum(long now)
    {
        if(audio==null || (ChartLayer.Visibility!=Visibility.Visible && ShareSpectrum.IsChecked!=true))
        {if(chart!=null)ClearChart();return;}
        var window=audio.Analysis.Snapshot(now);
        if(window==null)
        {
            if(chart!=null){ClearChart();RefreshFeed();}
            return;
        }
        if(chart!=null && now-chartAt<950)return;
        chart=SpectrumChart.Draw(window);
        chartAt=now;
        SpectrumPreview.Source=chart.Image;
        Waiting.Visibility=Visibility.Collapsed;
    }
    void PetCat(object sender,RoutedEventArgs e)
    {
        var time=TimeSpan.FromMilliseconds(1050);
        bool animate=SystemParameters.ClientAreaAnimation;
        PlayerCat.FloatHeart.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty,
            new DoubleAnimation(0,animate?-44:0,time){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});
        PlayerCat.Heart.BeginAnimation(OpacityProperty,new DoubleAnimation(1,0,time)
        {EasingFunction=new CubicEase{EasingMode=EasingMode.EaseIn}});
    }
    void MoveCat(SoundInfo? mix)
    {
        if(!SystemParameters.ClientAreaAnimation || !Kitten.IsVisible || ChartLayer.IsVisible ||
            (mix==null && PlayerCat.Tilt.Angle==0 && PlayerCat.Lift.Y==0))return;
        double strength=mix==null?0:Math.Clamp((mix.LevelDb+58)/35,0,1);
        nod=!nod;
        var ease=new SineEase{EasingMode=EasingMode.EaseInOut};
        var movement=new DoubleAnimation((nod?1:-1)*strength*6,TimeSpan.FromMilliseconds(460)){EasingFunction=ease};
        PlayerCat.Tilt.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty,movement);
        FriendCat.Tilt.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty,
            new DoubleAnimation((nod?-1:1)*strength*6,TimeSpan.FromMilliseconds(460)){EasingFunction=ease});
        PlayerCat.Lift.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty,
            new DoubleAnimation(nod?-strength*6:0,TimeSpan.FromMilliseconds(460)){EasingFunction=ease});
    }
}
