using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MuseTogether;

public partial class MainWindow
{
    readonly Dictionary<string,(TextBlock State,long Since)> awaiting=new();
    void DraftChanged(object sender,TextChangedEventArgs e)
    {
        if(DraftHint!=null)DraftHint.Visibility=Draft.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
    }
    void DraftKey(object sender,KeyEventArgs e)
    {
        if(e.Key!=Key.Enter || Keyboard.Modifiers!=ModifierKeys.None)return;
        e.Handled=true;
        PostClick(sender,e);
    }
    void NudgeClick(object sender,RoutedEventArgs e)
    {
        if(desktop==null)return;
        if(recoveryAction){RoomClick(Setup,e);return;}
        Copy(Companion.Nudge(liveDirectory),L("提醒已复制，粘贴到 Muse 原聊天即可。"));
    }
    void PostClick(object sender,RoutedEventArgs e)
    {
        var line=Draft.Text.Trim();
        if(line.Length==0){Draft.Focus();return;}
        if(desktop==null)
        {
            Status.Text=L(setupCopied?"恢复陪听":"只需发一次，接入聊天并设置每 2 分钟检查一次。");
            RoomSetup.Focus();
            return;
        }
        try
        {
            var id=desktop.Post(line,DateTimeOffset.Now);
            Draft.Clear();
            var label=AddMessage(true,line,L("已写入 · 等待回复"));
            awaiting.Add(id,(label,Environment.TickCount64));
            RefreshFeed();
            if(desktop!=null)
            {
                Status.Text=L("留言已写入本地文件，尚未确认 Muse 读取。");
                DrawPresence(Environment.TickCount64);
            }
            Draft.Focus();
        }
        catch(InvalidOperationException ex){Status.Text=L(ex.Message);}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        {Status.Text=L("留言写入失败，草稿已保留。请检查文件夹权限。");}
    }
    internal TextBlock AddMessage(bool mine,string line,string state,DateTimeOffset? restored=null)
    {
        bool scroll=mine || restored!=null || followLatest;
        Intro.Visibility=Visibility.Collapsed;
        var bubble=mine?MyBubble:MuseBubble;
        var last=mine?MyLast:MuseLast;
        if(!mine && restored==null)SetupNotice.Visibility=Visibility.Collapsed;
        if(restored==null)
        {
        bubble.Visibility=Visibility.Visible;last.Text=line.ReplaceLineEndings(" ");
        bubble.ToolTip=new ToolTip{Content=new TextBlock{Text=line,Foreground=Brushes.White,
            TextWrapping=TextWrapping.Wrap,FontSize=17,MaxWidth=420,MaxHeight=410},
            Background=new SolidColorBrush(Color.FromRgb(45,40,68)),Padding=new Thickness(14)};
        ToolTipService.SetInitialShowDelay(bubble,250);
        ToolTipService.SetShowDuration(bubble,30000);
        }
        var stamp=restored??DateTimeOffset.Now;
        if(restored==null && remember)SaveLine(SavedLine.Create(mine,line,stamp,RememberSong.IsChecked==true?track:null));
        var alignment=mine?HorizontalAlignment.Left:HorizontalAlignment.Right;
        var panel=new StackPanel{HorizontalAlignment=alignment,Margin=new Thickness(0,4,0,8)};
        var label=new TextBlock{Text=state,FontSize=12,TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis};
        var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=alignment};
        var time=stamp.ToLocalTime().ToString(restored==null?"  HH:mm  ·  ":"  MM-dd HH:mm  ·  ");
        var name=new TextBlock{Text=(mine?L("我"):friendName)+time,Tag=time,MaxWidth=165,TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=12};
        label.SetResourceReference(TextBlock.ForegroundProperty,"Muted");
        name.SetResourceReference(TextBlock.ForegroundProperty,"Muted");
        if(!mine)panel.Tag=name;
        row.Children.Add(name);row.Children.Add(label);panel.Children.Add(row);
        var message=new TextBlock{Text=line,TextWrapping=TextWrapping.Wrap,FontSize=16,LineHeight=23};
        message.SetResourceReference(TextBlock.ForegroundProperty,mine?"MineInk":"MuseInk");
        var container=new Border{
            Child=message,Padding=new Thickness(13,8,13,9),Margin=new Thickness(0,4,0,0),
            CornerRadius=mine?new CornerRadius(3,14,14,14):new CornerRadius(14,3,14,14)};
        container.SetResourceReference(Border.BackgroundProperty,mine?"MineFill":"MuseFill");
        panel.Children.Add(container);
        panel.MaxWidth=BubbleWidth(ThreadView.ActualWidth);
        Messages.Children.Add(panel);
        if(Messages.Children.Count>100)Messages.Children.RemoveAt(0);
        if(scroll)LatestClick(this,new());
        return label;
    }
    bool followLatest=true;
    static double BubbleWidth(double width)=>Math.Clamp(width*.87,190,680);
    void LatestClick(object sender,RoutedEventArgs e)
    {
        followLatest=true;
        Latest.Visibility=Visibility.Collapsed;
        ThreadView.ScrollToEnd();
    }
    void ChatScrolled(object sender,ScrollChangedEventArgs e)
    {
        if(e.OriginalSource!=ThreadView)return;
        bool bottom=ThreadView.ScrollableHeight-ThreadView.VerticalOffset<=6;
        if(!bottom && followLatest && (e.ExtentHeightChange!=0 || e.ViewportHeightChange!=0))
        {
            ThreadView.ScrollToEnd();
            return;
        }
        followLatest=bottom;
        Latest.Visibility=bottom?Visibility.Collapsed:Visibility.Visible;
    }
    void ResizeBubbles(object sender,SizeChangedEventArgs e)
    {
        foreach(FrameworkElement bubble in Messages.Children)bubble.MaxWidth=BubbleWidth(e.NewSize.Width);
    }
    void ToggleGreetings(object sender,RoutedEventArgs e)
    {
        SaveSession();
        if(desktop==null)
        {
            if(Greetings.IsChecked==true)Status.Text=L("开始桌面共享后可接收主动消息。此开关不会唤醒 Muse。");
            return;
        }
        try{desktop.Greetings(Greetings.IsChecked==true);}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        {Status.Text=L("主动消息文件被占用，请检查共享目录。");Disconnect();return;}
        Status.Text=desktop.GreetingFile!=null?L("允许 Muse 在没有待回复留言时主动写信。此开关无法唤醒 Muse。"):L("已关闭主动消息，正常回信不受影响。");
        RefreshFeed();
    }
    internal void PollChat(long now)
    {
        if(desktop==null)return;
        CheckReceipt(now);
        if(desktop==null)return;
        try
        {
            if(desktop.ReadGreeting() is {} greeting)
            {
                AddMessage(false,greeting,L("主动来信"));
                RefreshFeed();
                if(desktop==null)return;
                Status.Text=L("收到一条主动来信。");
            }
            if(awaiting.Count==0)return;
            var reply=desktop.ReadReply();
            if(reply is {} r && awaiting.Remove(r.Id,out var original))
            {
                original.State.Text=L("已回复");
                var label=AddMessage(false,r.Text,L("本地回信"));
                if(original.State.Parent is StackPanel meta && meta.Parent is StackPanel group &&
                    group.Children[1] is Border {Child:TextBlock msg})
                    label.ToolTip=msg.Text;
                RefreshFeed();
                if(desktop==null)return;
                Status.Text=L("收到本地回信。");
            }
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        {Status.Text=L("本地回信暂时无法读取，请检查文件权限。");}
        finally{DrawPresence(now);}
    }
    void RoomState(bool open)
    {
        SetupLabels();
        if(open){ResetPresence();return;}
        SetupNotice.Visibility=Visibility.Collapsed;
        foreach(var pair in awaiting.Values)pair.State.Text=L("共享已结束 · 未收到回复");
        awaiting.Clear();
        ResetPresence();
    }
}
