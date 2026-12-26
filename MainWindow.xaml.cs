using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace MuseTogether;

public partial class MainWindow : Window
{
    readonly Players players=new();
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(500)};
    Players.Choice choice=Players.Auto;
    OutputMeter? audio;
    DesktopFeed? desktop;
    long published;
    Track? track;
    readonly ListeningTrail trail=new();
    long lastMedia, mediaTime, connectTime;
    bool changing, reading, done;
    public MainWindow():this(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MuseTogether","Avatars")){}
    internal MainWindow(string avatarDir,string? sharedDirectory=null)
    {
        liveDirectory=sharedDirectory??DesktopFeed.Location;
        AvatarDir=avatarDir;
        InitializeComponent();
        VoiceMode.SelectedIndex=1;
        ApplyTheme(0);
        FriendCat.Paint("蓝莓");
        Apps.ItemsSource=players.Items;
        Apps.SelectedIndex=0;
        DrawRecord();
        foreach(var name in Texts.Names)LanguagePicker.Items.Add(new System.Windows.Controls.ComboBoxItem{Content=name});
        LanguagePicker.Items.Add(systemLanguage);
        LanguagePicker.SelectedIndex=Texts.AutoIndex;
        timer.Tick+=(_,_)=>Tick();
        Loaded+=(_,_)=>{LoadProfile();LoadPhotos();RestoreSession();ResumeIfEnabled();timer.Start();Tick();};
        Closed+=(_,_)=>{done=true;modelDownload?.Cancel();SaveSession();StopAnimations();timer.Stop();Disconnect();EndDictation();audio?.Dispose();};
    }
    void ClipArt(object sender,SizeChangedEventArgs e)
    {
        SizeStage(e.NewSize);
        ArtPanel.Clip=new RectangleGeometry(new Rect(0,0,e.NewSize.Width,e.NewSize.Height+18),18,18);
    }
    readonly ScaleTransform starScale=new();
    readonly ScaleTransform treeScale=new();
    void DrawRecord()
    {
        Brush ColorOf(string hex)=> (Brush)new BrushConverter().ConvertFromString(hex)!;
        var random=new Random(43);
        for(int i=0;i<66;i++)
        {
            double size=1+random.NextDouble()*2;
            var star=new System.Windows.Shapes.Path
            {
                Data=i%9==0?Geometry.Parse("M0,-6 Q.4,-.6 4,0 Q.4,.6 0,6 Q-.4,.6 -4,0 Q-.4,-.6 0,-6"):
                    new EllipseGeometry(new Point(0,0),size/2,size/2),
                RenderTransform=starScale,Fill=ColorOf("#FFF2EA"),Opacity=.45+random.NextDouble()*.55
            };
            System.Windows.Controls.Canvas.SetLeft(star,random.Next(700));
            System.Windows.Controls.Canvas.SetTop(star,random.Next(116));
            Stars.Children.Add(star);
        }
        var fir=Geometry.Parse("M15,0 L23,27 20,26 27,43 23,41 30,60 0,60 7,41 3,43 10,26 7,27 Z");
        for(int i=0;i<48;i++)
        {
            double x=i<24?i*8:700-(i-24)*8;
            double height=18+random.Next(58)+Math.Abs(x-350)*.25-46;
            var tree=new System.Windows.Shapes.Path{Data=fir,Stretch=Stretch.Fill,Width=height*.47,Height=height,
                RenderTransformOrigin=new Point(.5,1),RenderTransform=treeScale};
            tree.SetResourceReference(Shape.FillProperty,i%2==0?"Trees":"Forest");
            System.Windows.Controls.Canvas.SetLeft(tree,x);
            System.Windows.Controls.Canvas.SetTop(tree,239-height);
            Pines.Children.Add(tree);
        }
        void Disc(double d,Brush fill)
        {
            var circle=new Ellipse{Width=d,Height=d,Fill=fill};
            CanvasPos(circle,(230-d)/2,(230-d)/2);
        }
        void CanvasPos(UIElement element,double x,double y)
        {
            System.Windows.Controls.Canvas.SetLeft(element,x);System.Windows.Controls.Canvas.SetTop(element,y);
            Record.Children.Add(element);
        }
        var vinyl=new LinearGradientBrush{StartPoint=new(0,0),EndPoint=new(1,1)};
        foreach(var (offset,color) in new[]{(0,"#121420"),(.31,"#292537"),(.45,"#51495F"),(.62,"#1A1926"),(1,"#090A13")})
            vinyl.GradientStops.Add(new(((SolidColorBrush)ColorOf(color)).Color,offset));
        Disc(230,vinyl);
        for(int i=0;i<5;i++)
        {
            Disc(220-7*i,Brushes.Transparent);
            var line=(Ellipse)Record.Children[Record.Children.Count-1];
            line.Stroke=ColorOf("#35C7BADA");line.StrokeThickness=.7;
        }
    }

    async Task Fetch()
    {
        reading=true;
        var selected=choice;
        try
        {
            var data=await players.Read(selected);
            if(done || selected!=choice)return;
            bool changed=(track?.App,track?.Title,track?.Artist)!=(data?.App,data?.Title,data?.Artist);
            bool seek=track?.Seconds is double previous && data?.Seconds is double current && Math.Abs(current-previous)>4;
            if(changed || seek){CancelDrag();ResetSpeech();ResetSpectrum();}
            if(changed || (seek && data?.Seconds is <5))trackSince=DateTimeOffset.Now;
            if(changed)ClearArt();
            if(selected.Session==null && selected!=Players.Auto && selected!=Players.None && data!=null)
                choice=players.Items.FirstOrDefault(x=>x.Session!=null&&x.Name==selected.Name)??choice;
            track=data; mediaTime=Environment.TickCount64;
            if(track!=null && players.Thumbnail!=null && Environment.TickCount64>=nextCover)
                _=ReadCover(players.Thumbnail,coverVersion);
            if(changed || seek)RefreshFeed();
            if(!Apps.IsDropDownOpen)
            {
                changing=true;
                if(!players.Items.Contains(choice))players.Items.Add(choice);
                Apps.ItemsSource=players.Items;
                Apps.SelectedItem=players.Items.First(x=>x==choice);
                changing=false;
            }
        }
        catch { if(track!=null){ResetSpeech();ResetSpectrum();}track=null;ClearArt();RefreshFeed();Status.Text=L("无法读取播放信息，仍可分析系统声音。"); }
        finally {reading=false;}
    }
    void AudioClick(object sender,RoutedEventArgs e)
    {
        if(Audio.IsChecked!=true){EndDictation();audio?.Dispose();audio=null;ResetSpectrum();Status.Text=L("声音分析和听写已停止。");RefreshFeed();return;}
        try {audio=new();audio.Start();Status.Text=L("仅分析默认输出设备。如更换耳机或扬声器，请重新勾选。");}
        catch {audio?.Dispose();audio=null;Audio.IsChecked=false;Status.Text=L("声音分析启动失败，请检查默认输出设备。");}
    }
    Moment Snapshot()=>new(DateTimeOffset.UtcNow,track,audio?.Analyzer.Snapshot(Environment.TickCount64),
        RecentSpeech(),
        ShareSpectrum.IsChecked==true?chart?.Summary:null);
    void Tick()
    {
        long now=Environment.TickCount64;
        if(!reading && (lastMedia==0 || now-lastMedia>=950)){lastMedia=now;_=Fetch();}
        if(track!=null && now-mediaTime>4000){track=null;ClearArt();ResetSpeech();ResetSpectrum();RefreshFeed();}
        if(audio?.Ended==true){Audio.IsChecked=false;AudioClick(this,new());Status.Text=L("输出设备已断开，请重新开启分析。");}
        UpdateSpectrum(now);
        var m=Snapshot();
        MoveCat(m.SystemMix);
        Source.Text=track!=null ? L(track.App)+"  ·  "+L(track.State) : L("等待播放");
        Song.Text=string.IsNullOrEmpty(track?.Title) ? audio!=null?L("正在听系统声音"):L("放一首喜欢的歌吧"):track.Title;
        Song.ToolTip=track?.Title;
        Artist.Text=track==null ? choice==Players.None?L("媒体信息已关闭"):choice!=Players.Auto?L("等待选中的会话，可切回自动跟随"):L("打开播放器，和 Muse 一起听。") :
            string.IsNullOrEmpty(track.Artist) ? L(track.App) : track.Artist;
        Play.Content=track?.State=="播放中" ? "\uE769":"\uE768";
        Transport.IsEnabled=track!=null;
        Spin(track?.State=="播放中");
        UpdatePosition();
        Level.Value=65+(m.SystemMix?.LevelDb??-65);
        Level.ToolTip=m.SystemMix?.PulseBpm is int beat ? $"≈ {beat} BPM":L("暂无稳定节拍");
        Observation.Text=m.SystemMix is {} s?L(s.Change)+$" · {s.LevelDb} dBFS · "+L("低 / 中 / 高")+$" {s.BassPercent}/{s.MidPercent}/{s.HighPercent}%":
            audio!=null?L("等待声音信号，静音或受保护的内容可能没有数据。"):L("打开声音分析，小猫就会跟着音乐轻轻点头。");
        if(desktop!=null && AutoJoin.IsChecked!=true && now-connectTime>=3600000)
        {
            Status.Text=L("本次桌面共享已满一小时，已自动停止。");
            Disconnect();return;
        }
        PollProfile();PollChat(now);
        if(desktop!=null && now-published>=1900)RefreshFeed();
    }
    void AppChanged(object sender,System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if(changing || Apps.SelectedItem is not Players.Choice c)return;
        choice=c;track=null;lastMedia=0;CancelDrag();UpdatePosition();
        ResetSpeech();ResetSpectrum();ClearArt();RefreshFeed();
    }
    async void ControlClick(object sender,RoutedEventArgs e)
    {
        if(track==null || players.Current is not {} session)return;
        try
        {
            bool ok=((sender as FrameworkElement)?.Tag as string) switch
            {
                "prev"=>await session.TrySkipPreviousAsync(),
                "next"=>await session.TrySkipNextAsync(),
                _=>await session.TryTogglePlayPauseAsync()
            };
            if(!ok) Status.Text=L("该播放器不支持此操作。");
        }
        catch {Status.Text=L("播放会话已变化。");}
    }
    void Copy(string text,string tip)
    {
        try{Clipboard.SetText(text);Status.Text=tip;}
        catch {Status.Text=L("剪贴板被占用，请重试。");}
    }
    void CopyMoment(object sender,RoutedEventArgs e)=>Copy(Snapshot().Description(),L("已复制文字摘要，可粘贴到 Muse 原聊天。"));
    void Guide(object sender,RoutedEventArgs e)=>MessageBox.Show(this,
        L("只需发一次，接入聊天并设置每 5 分钟检查一次。")+"\n\n"+L("自动陪听期间关闭软件或停止共享即可暂停。再次启动会自动恢复。")+
        "\n\n"+L("同歌回忆 · 分享上次的一句")+"\n"+L("同一歌手和歌名再次出现时，仅附上你之前的一条短留言。"),"Muse Together");
    internal void Disconnect()
    {
        var old=desktop;desktop=null;trail.Clear();
        RoomState(false);
        Folder.IsEnabled=false;
        Badge.Text=L("●   仅预览");
        Badge.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty,"SeaInk");
        try {old?.Dispose();}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        {Status.Text=L("已停止更新。文件被占用，请检查并清理 ")+liveDirectory;}
    }
    void RefreshFeed()
    {
        if(desktop==null)return;
        try
        {
            var moment=Snapshot();
            if(remember && RememberSong.IsChecked==true)
                moment=moment with {Memory=SavedLine.Recall(recentLines,track,trackSince)};
            if(moment.Media?.State=="播放中" && moment.SystemMix!=null)
                moment=moment with {Trail=trail.Update(Environment.TickCount64,moment.SystemMix)};
            else trail.Clear();
            var art=ShareCover.IsChecked==true?coverBytes:null;
            desktop.Publish(moment,art,moment.SpectralHint!=null?chart?.Png:null);
            published=Environment.TickCount64;
            Detail.Text=DateTime.Now.ToString("HH:mm:ss")+" · "+L("已更新")+" · "+L("摘要")+(moment.SystemMix!=null && moment.SpectralHint!=null?" / "+L("频谱"):"")+(moment.Speech!=null?" / "+L("听写"):"")+(art!=null?" / "+L("封面"):"");
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        {
            Status.Text=L("写入失败，已停止共享。请检查文件占用或权限。");
            Disconnect();
        }
    }
    void LinkClick(object sender,RoutedEventArgs e)
    {
        if(desktop!=null){Status.Text=L(setupCopied?"刚才的分享已停止。任务仍在 Muse 中，未共享时会静默跳过。":"桌面共享已停止。");Disconnect();return;}
        if(AutoJoin.IsChecked!=true && MessageBox.Show(this,L("共享播放信息及已选内容。系统声音可能包含通话。此文件夹可由本机应用读写，消息来源无法验证。Muse 可能将内容发送到云端。一小时后自动停止。继续吗？")+
            "\n\n"+liveDirectory+(EditProfile.IsChecked==true?"\n"+L("已允许本地文件修改 Muse 在本软件里的昵称和头像。"):""),
            L("开始桌面共享"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        StartSharing();
    }
    bool StartSharing()
    {
        try
        {
            desktop=new(liveDirectory){AcceptProfile=EditProfile.IsChecked==true};connectTime=Environment.TickCount64;
            desktop.Greetings(Greetings.IsChecked==true);
            RoomState(true);
            Badge.Text=L("●   桌面共享中");
            Badge.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty,"SeaInk");
            Folder.IsEnabled=true;
            Status.Text=L(setupCopied?"等待下次查看":"只需发一次，接入聊天并设置每 5 分钟检查一次。");
            RefreshFeed();
            return desktop!=null;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        {Disconnect();Status.Text=L("无法打开共享目录。请检查权限、同名文件或是否有另一个窗口正在共享。");return false;}
    }
    void OpenFolder(object sender,RoutedEventArgs e)
    {
        try {System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(liveDirectory){UseShellExecute=true});}
        catch {Status.Text=liveDirectory;}
    }
}
