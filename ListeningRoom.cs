using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace MuseTogether;

public partial class MainWindow
{
    bool compact,settings,rotating;
    readonly string AvatarDir;
    bool horizontalRoom,chatFocused;
    double wideChatShare,stackChatShare;
    const double dividerSize=16;
    void LayoutChanged(object sender,SizeChangedEventArgs e)
        =>UpdateRoomSize(e.NewSize.Width,e.NewSize.Height);
    void RoomChanged(object sender,SizeChangedEventArgs e)
        =>ArrangeConversation(e.NewSize.Width,e.NewSize.Height);
    void UpdateRoomSize(double width,double height)
    {
        if(width<=0 || height<=0)return;
        compact=width<790;
        if(!compact)settings=false;
        Tagline.Visibility=width<650?Visibility.Collapsed:Visibility.Visible;
        Brand.FontSize=width<410?15:width<475?18:25;
        BadgeBox.Padding=width<410?new Thickness(7,4,7,4):new Thickness(13,6,13,6);
        Badge.FontSize=width<410?11:12;
        SetPane();
        double side=compact||!SideVisible?0:Math.Clamp(width*.255,326,396);
        Rail.Width=new GridLength(side);
        Gap.Width=new GridLength(side==0?0:16);
        ArrangeConversation(width-(side==0?0:side+16),RoomPane.ActualHeight);
    }
    void ArrangeConversation(double width,double height)
    {
        if(width<1 || height<1)return;
        bool lyrics=LyricsBand.Visibility==Visibility.Visible;
        bool shortRoom=height<520;
        horizontalRoom=!chatFocused && width>=930;
        bool split=horizontalRoom;
        double usable=width-dividerSize;
        double chatWidth=split?Math.Clamp(usable*(wideChatShare>0?wideChatShare:.365),356,usable-500):0;
        if(wideChatShare==0)chatWidth=Math.Min(chatWidth,670);
        double room=split?usable-chatWidth:width;
        double limit=height-dividerSize-(shortRoom?219:277)-(lyrics?(height<470?38:shortRoom?64:88):0);
        double chatHeight=Math.Clamp((height-dividerSize)*(stackChatShare>0?stackChatShare:lyrics ? .39 : .425),
            Math.Min(160,Math.Max(120,limit)),Math.Max(120,limit));

        ChatColumn.Width=new GridLength(chatWidth);
        PlayerRow.Height=chatFocused?GridLength.Auto:new GridLength(1,GridUnitType.Star);
        ChatRow.Height=chatFocused?new GridLength(1,GridUnitType.Star):new GridLength(split?0:chatHeight);
        Grid.SetRow(ChatCard,split?0:2);
        Grid.SetColumn(ChatCard,split?2:0);
        Grid.SetRow(ChatDivider,split?0:1);
        Grid.SetColumn(ChatDivider,split?1:0);
        ChatDivider.Height=split?double.NaN:dividerSize;
        ChatDivider.Width=split?dividerSize:double.NaN;
        ChatDivider.Cursor=split?System.Windows.Input.Cursors.SizeWE:System.Windows.Input.Cursors.SizeNS;
        ChatDivider.Tag=split?"Vertical":"Horizontal";
        ChatDivider.Visibility=chatFocused?Visibility.Collapsed:Visibility.Visible;
        ChatCard.Margin=chatFocused?new Thickness(0,14,0,0):new Thickness(0);
        ChatCard.Padding=shortRoom?new Thickness(12,7,12,9):split?new Thickness(16,16,16,16):new Thickness(18,11,18,12);
        ArtFrame.Visibility=ChartButton.Visibility=chatFocused?Visibility.Collapsed:Visibility.Visible;
        bool slim=shortRoom || chatFocused;
        Artist.Visibility=slim?Visibility.Collapsed:Visibility.Visible;
        ControlsPanel.Margin=slim?new Thickness(14,6,14,8):split?new Thickness(22,18,22,20):new Thickness(18,12,18,14);
        ChartButton.Margin=slim?new Thickness(0,0,0,6):new Thickness(0,4,0,0);
        CopyLabel.Visibility=LyricLabel.Visibility=room<480?Visibility.Collapsed:Visibility.Visible;
        LyricsButton.Margin=new Thickness(0,ChartButton.Margin.Top,chatFocused?0:7,slim?6:0);
        bool shortLyrics=height<470;
        LyricsHeader.Visibility=shortLyrics?Visibility.Collapsed:Visibility.Visible;
        LyricsBand.Padding=shortLyrics?new Thickness(10,4,10,4):new Thickness(12,7,12,7);
        LyricsBand.Margin=new Thickness(0,0,0,shortLyrics?6:11);
        VoiceLine.MaxHeight=shortRoom?22:44;
        Draft.MaxLines=shortRoom&&!chatFocused?1:3;
    }
    void SizeStage(Size size)
    {
        if(size.Width<1 || size.Height<1)return;
        // Let the mountains fill the frame but keep the stars round and the trees rooted.
        double aspect=size.Width*256/(size.Height*700);
        starScale.ScaleX=Math.Min(1,1/aspect);
        starScale.ScaleY=Math.Min(1,aspect);
        treeScale.ScaleY=Math.Clamp(aspect*1.24,.38,1.1);
        double room=Math.Min(size.Width,Stage.MaxWidth);
        double face=Math.Clamp(Math.Min(room*.152,size.Height*.37),46,158);
        Moon.Width=Moon.Height=Math.Clamp(Math.Min(room*.132,size.Height*.4),45,154);
        Kitten.Height=Kitten.Width=MuseAvatar.Height=MuseAvatar.Width=face;
        Stage.Margin=new Thickness(6,size.Height<160?27:34,6,6);
        SizeStageMessages(room,face);
    }
    void ResizeChat(object sender,System.Windows.Controls.Primitives.DragDeltaEventArgs e)
    {
        double w=RoomPane.ActualWidth,h=RoomPane.ActualHeight;
        if(horizontalRoom)wideChatShare=Math.Clamp((ChatCard.ActualWidth-e.HorizontalChange)/(w-dividerSize),.16,.76);
        else stackChatShare=Math.Clamp((ChatCard.ActualHeight-e.VerticalChange)/(h-dividerSize),.12,.85);
        ArrangeConversation(w,h);
    }
    void FinishResize(object sender,System.Windows.Controls.Primitives.DragCompletedEventArgs e)=>SaveSession();
    void ResetChatSize(object sender,System.Windows.Input.MouseButtonEventArgs e)
    {
        if(horizontalRoom)wideChatShare=0;else stackChatShare=0;
        ArrangeConversation(RoomPane.ActualWidth,RoomPane.ActualHeight);
        SaveSession();
        e.Handled=true;
    }
    void FocusChat(object sender,RoutedEventArgs e)
    {
        chatFocused=!chatFocused;
        RefreshChatActions();
        ArrangeConversation(RoomPane.ActualWidth,RoomPane.ActualHeight);
        if(chatFocused)Draft.Focus();
    }
    void RefreshChatActions()
    {
        ChatDivider.ToolTip=L("拖动调整聊天空间，双击恢复默认比例。");
        string title=L(chatFocused?"恢复唱片布局":"展开聊天，保留播放控制");
        ChatFocus.ToolTip=title;
        System.Windows.Automation.AutomationProperties.SetName(ChatFocus,title);
        FocusIcon.Data=Geometry.Parse(chatFocused?
            "M1,6 H6 V1 M6,6 L1,1 M10,15 V10 H15 M10,10 L15,15":
            "M1,6 V1 H6 M1,1 L7,7 M10,15 H15 V10 M15,15 L9,9");
        Latest.Content=L("回到最新消息")+"  ↓";
    }
    void SizeStageMessages(double room,double face)
    {
        double font=room>=950?20:room>=730?18:room>=540?17:15;
        double line=Math.Ceiling(font*1.4);
        double gap=ArtPanel.ActualHeight>=250?10:6;
        double pad=ArtPanel.ActualHeight>=300?11:ArtPanel.ActualHeight>=220?8:5;
        double free=ArtPanel.ActualHeight-Stage.Margin.Top-Stage.Margin.Bottom-face-gap-2*pad;
        bool captions=free>=2*line+34;
        MyCaption.Visibility=MuseCaption.Visibility=captions?Visibility.Visible:Visibility.Collapsed;
        int rows=Math.Clamp((int)((free-(captions?34:0))/line),1,5);
        double inset=room>=730?16:room>=540?12:8;
        MyBubble.Padding=MuseBubble.Padding=new Thickness(inset,pad,inset,pad);
        MyBubble.Margin=MuseBubble.Margin=new Thickness(4,gap,4,0);
        MyLast.FontSize=MuseLast.FontSize=font;
        MyLast.LineHeight=MuseLast.LineHeight=line;
        MyLast.MaxHeight=MuseLast.MaxHeight=line*rows;
    }
    bool sidebarHidden,fullscreen,fullPane;
    WindowState previousState;
    bool SideVisible=>compact?settings:fullscreen?fullPane:!sidebarHidden;
    void SetPane()
    {
        bool visible=SideVisible;
        SettingsPane.Visibility=visible?Visibility.Visible:Visibility.Collapsed;
        RoomPane.Visibility=compact && visible?Visibility.Collapsed:Visibility.Visible;
        Grid.SetColumn(SettingsPane,compact?0:2);
        string tip=L(visible?"隐藏设置栏":"显示设置栏");
        SwitchPane.ToolTip=tip;
        System.Windows.Automation.AutomationProperties.SetName(SwitchPane,tip);
        PanelArrow.Data=Geometry.Parse(visible?"M4,5 L7,8 4,11":"M7,5 L4,8 7,11");
        string fullTip=L(fullscreen?"退出全屏":"进入全屏");
        FullButton.ToolTip=fullTip+(fullscreen?"  ·  Esc / F11":"  ·  F11");
        System.Windows.Automation.AutomationProperties.SetName(FullButton,fullTip);
        FullIcon.Data=Geometry.Parse(fullscreen?"M1,6 H6 V1 M11,1 V6 H16 M16,11 H11 V16 M6,16 V11 H1":
            "M1,6 V1 H6 M11,1 H16 V6 M16,11 V16 H11 M6,16 H1 V11");
    }
    void SwitchClick(object sender,RoutedEventArgs e)
    {
        if(compact)settings=!settings;
        else if(fullscreen)fullPane=!fullPane;
        else sidebarHidden=!sidebarHidden;
        UpdateRoomSize(Layout.ActualWidth,Layout.ActualHeight);
        if(!fullscreen && !compact)SaveSession();
    }
    void WindowKey(object sender,System.Windows.Input.KeyEventArgs e)
    {
        if(drag!=null && e.Key==System.Windows.Input.Key.Escape)
        {
            CancelDrag();UpdatePosition();e.Handled=true;return;
        }
        if(chatFocused && e.Key==System.Windows.Input.Key.Escape)
        {
            FocusChat(sender,e);e.Handled=true;return;
        }
        if(e.Key!=System.Windows.Input.Key.F11 && !(fullscreen && e.Key==System.Windows.Input.Key.Escape))return;
        e.Handled=true;
        if(!e.IsRepeat)FullClick(sender,e);
    }
    void FullClick(object sender,RoutedEventArgs e)
    {
        settings=fullPane=false;
        if(!fullscreen)
        {
            previousState=WindowState;
            fullscreen=true;
            WindowState=WindowState.Normal;
            WindowStyle=WindowStyle.None;
            ResizeMode=ResizeMode.NoResize;
            WindowState=WindowState.Maximized;
        }
        else
        {
            WindowState=WindowState.Normal;
            WindowStyle=WindowStyle.SingleBorderWindow;
            ResizeMode=ResizeMode.CanResize;
            WindowState=previousState;
            fullscreen=false;
        }
        UpdateRoomSize(Layout.ActualWidth,Layout.ActualHeight);
    }
    void Spin(bool playing)
    {
        bool active=playing && !chatFocused && SystemParameters.ClientAreaAnimation && WindowState!=WindowState.Minimized &&
            ChartLayer.Visibility!=Visibility.Visible && !settings;
        if(active==rotating)return;
        rotating=active;
        double angle=Rotation.Angle%360;
        Rotation.BeginAnimation(RotateTransform.AngleProperty,null);
        Rotation.Angle=angle;
        if(active)Rotation.BeginAnimation(RotateTransform.AngleProperty,new DoubleAnimation(angle,angle+360,
            TimeSpan.FromSeconds(26)){RepeatBehavior=RepeatBehavior.Forever});
    }
    static BitmapSource Photo(string path)
    {
        using var stream=File.OpenRead(path);
        if(stream.Length>16*1024*1024)throw new InvalidDataException();
        var frame=BitmapFrame.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
        if((long)frame.PixelWidth*frame.PixelHeight>48000000 || Math.Min(frame.PixelWidth,frame.PixelHeight)<1)
            throw new InvalidDataException();
        stream.Position=0;
        var picture=new BitmapImage();
        picture.BeginInit();picture.CacheOption=BitmapCacheOption.OnLoad;picture.StreamSource=stream;
        if(frame.PixelWidth>frame.PixelHeight)picture.DecodePixelWidth=Math.Min(768,frame.PixelWidth);
        else picture.DecodePixelHeight=Math.Min(768,frame.PixelHeight);
        picture.EndInit();picture.Freeze();
        return picture;
    }
    void SetPhoto(bool mine,BitmapSource? source)
    {
        int i=mine?0:1;
        animations[i]?.Stop();animations[i]=null;
        (mine?MyPhoto:MusePhoto).Source=source;
        FrameworkElement fallback=mine?MyDefault:MuseDefault;
        fallback.Visibility=source==null?Visibility.Visible:Visibility.Collapsed;
    }
    string PhotoPath(bool mine)=>Path.Combine(AvatarDir,mine?"player.png":"muse.png");
    void SavePhoto(bool mine,BitmapSource photo)
    {
        Directory.CreateDirectory(AvatarDir);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(photo));
        var dest=PhotoPath(mine);
        using(var stream=File.Create(dest+".tmp"))encoder.Save(stream);
        File.Move(dest+".tmp",dest,true);
        File.Delete(GifPath(mine));
    }
    internal void LoadPhotos()
    {
        foreach(bool mine in new[]{true,false})
        {
            try
            {
                if((mine||styleKey=="gif")&&File.Exists(GifPath(mine)))
                    DisplayGif(mine,new AvatarGif(File.ReadAllBytes(GifPath(mine))));
                else if((mine||styleKey=="png")&&File.Exists(PhotoPath(mine)))SetPhoto(mine,Photo(PhotoPath(mine)));
            }
            catch {Status.Text=L("有一张头像无法读取，已使用默认头像。");}
        }
    }
    void AvatarClick(object sender,RoutedEventArgs e)
    {
        bool mine=sender is Button {Tag:"me"};
        var menu=new ContextMenu{PlacementTarget=(Button)sender,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
        void Option(string title,Action action)
        {
            var item=new MenuItem{Header=title};
            item.Click+=(_,_)=>{
                try{action();}
                catch{Status.Text=L("图片无效或过大，请选择较小的 GIF、PNG 或 JPG。");}
            };
            menu.Items.Add(item);
        }
        Option(mine?L("选择我的头像…"):L("选择 Muse 的头像…"),()=>{
            var dialog=new Microsoft.Win32.OpenFileDialog{Filter="GIF / PNG / JPG / BMP|*.gif;*.png;*.jpg;*.jpeg;*.bmp",Title=L("头像仅保存于本机")};
            if(dialog.ShowDialog(this)!=true)return;
            if(Path.GetExtension(dialog.FileName).Equals(".gif",StringComparison.OrdinalIgnoreCase))
            {
                if(new FileInfo(dialog.FileName).Length>16*1024*1024)throw new InvalidDataException();
                SaveGif(mine,File.ReadAllBytes(dialog.FileName));
                Status.Text=L("头像已保存到本机，不会写入共享文件夹。");
                return;
            }
            var photo=Photo(dialog.FileName);
            if(mine){SavePhoto(true,photo);SetPhoto(true,photo);}
            else ApplyProfile(new(null,"png"),photo);
            Status.Text=L("头像已保存到本机，不会写入共享文件夹。");
        });
        Option(mine?L("恢复耳机小猫"):L("恢复蓝莓小猫和默认昵称"),()=>{
            if(!mine){ApplyProfile(new("Muse","蓝莓"),null);return;}
            if(File.Exists(PhotoPath(mine)))File.Delete(PhotoPath(mine));
            File.Delete(GifPath(mine));SetPhoto(mine,null);
            Status.Text=L("已恢复默认头像。");
        });
        if(!mine)foreach(var key in CatFace.Colors.Keys)
            Option(L(key)+(Texts.Index==0?"猫":""),()=>ApplyProfile(new(null,key),null));
        if(mine && MyPhoto.Source==null)Option(L("摸摸小猫  ♡"),()=>PetCat(sender,e));
        menu.IsOpen=true;
    }
}
