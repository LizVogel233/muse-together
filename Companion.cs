using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MuseTogether;

static class Companion
{
    // Keep task permissions fixed. The app can refine conversational cues with future snapshots.
    public static string Setup(string directory)
    {
        var name=$"MuseTogether.Prompts.setup-{Texts.Code}.txt";
        using var reader=new System.IO.StreamReader(typeof(Companion).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException(name));
        return reader.ReadToEnd().Trim().Replace("{{now}}",DesktopFeed.SnapshotPath(directory));
    }

    public static string Nudge(string directory)=>string.Format(
        Texts.Get("请重新读取“{0}”，按本地留言规则回复待处理消息。"),DesktopFeed.SnapshotPath(directory));

    public const string Advice="陪听提示 · 先看过去一分钟的变化和眼前这一小段，再接住我们上次聊到的话。听写可能错漏，只聊大意。混音可能包含别的应用，别假装听到原声，也别猜歌词或乐器。偶尔想起你确实记得的一句话，可以轻轻接回来，说说今天和那次有什么不同。没有印象就留在当下，不硬套回忆，不反复提同一件事。用你自己的语气说一两句，别报参数或每次都提问，也可以安静陪着。";
}

public partial class MainWindow
{
    readonly string liveDirectory;
    bool setupCopied;

    bool ConfirmAuto(bool first)=>MessageBox.Show(this,
        (first?L("首次接入会开启声音分析、频谱和主动来信，复制一段每 2 分钟检查一次的任务说明。发送后才会生效。")+"\n\n":"")+
        L("开启自动陪听？今后启动时恢复所选共享项和已开启的听写，直到停止共享或退出。系统混音可能包含通话。本机应用可读写共享文件，Muse 可能将内容发到云端。")+
        (EditProfile.IsChecked==true?"\n"+L("已允许本地文件修改 Muse 在本软件里的昵称和头像。"):"")+
        "\n\n"+liveDirectory,L("启动时自动陪听"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;

    void RoomClick(object sender,RoutedEventArgs e)
    {
        if(setupCopied && sender==RoomSetup && desktop==null){LinkClick(sender,e);return;}
        if(!setupCopied)
        {
            AutoJoin.IsChecked=false;
            if(!ConfirmAuto(true))return;
            if(desktop==null && !StartSharing()){AutoJoin.IsChecked=false;return;}
            if(desktop!.GreetingFile==null)
            {
                Greetings.IsChecked=true;
                ToggleGreetings(this,new());
                if(desktop==null){AutoJoin.IsChecked=false;return;}
            }
            if(audio==null){Audio.IsChecked=true;AudioClick(this,new());}
            ShareSpectrum.IsChecked=audio!=null;
            AutoJoin.IsChecked=true;
            RefreshFeed();
            SetupLabels();
            SaveSession();
            if(desktop==null)return;
        }
        else if(desktop==null)
        {
            LinkClick(sender,e);
            if(desktop==null)return;
        }
        try{Clipboard.SetText(Companion.Setup(liveDirectory));}
        catch{Status.Text=L("剪贴板被占用，请重试。");return;}
        SetupWasCopied();
    }

    internal void SetupWasCopied()
    {
        setupCopied=true;
        laterUntil=0;
        copiedUntil=Environment.TickCount64+90000;
        DrawPresence(Environment.TickCount64);
        SetupNotice.Visibility=Visibility.Visible;
        SetupLabels();
        Status.Text=L("已复制，请在 Muse 原聊天发送一次。");
        SaveSession();
    }

    void AutoClick(object sender,RoutedEventArgs e)
    {
        if(AutoJoin.IsChecked==true)
        {
            if(!setupCopied){RoomClick(Setup,e);return;}
            if(!ConfirmAuto(false)){AutoJoin.IsChecked=false;return;}
            ResumeIfEnabled();
        }
        else if(desktop!=null)LinkClick(sender,e);
        SetupLabels();
        SaveSession();
    }

    internal void ResumeIfEnabled()
    {
        if(AutoJoin.IsChecked!=true || desktop!=null)return;
        if(StartSharing())Status.Text=L("已自动开始共享 · 等待 Muse 下次查看");
    }

    void SetupLabels()
    {
        bool auto=AutoJoin.IsChecked==true,open=desktop!=null;
        var primary=setupCopied?Link:Setup;
        var secondary=setupCopied?Setup:Link;
        Grid.SetRow(primary,0);Grid.SetColumnSpan(primary,2);
        Grid.SetRow(secondary,2);Grid.SetColumnSpan(secondary,1);
        primary.ClearValue(MarginProperty);primary.ClearValue(PaddingProperty);primary.ClearValue(FontSizeProperty);
        primary.SetResourceReference(BackgroundProperty,"Accent");
        primary.SetResourceReference(ForegroundProperty,"OnAccent");
        primary.FontWeight=FontWeights.SemiBold;
        secondary.ClearValue(BackgroundProperty);secondary.ClearValue(ForegroundProperty);secondary.ClearValue(FontWeightProperty);
        secondary.Margin=new Thickness(0,0,4,0);secondary.Padding=new Thickness(4,8,4,8);secondary.FontSize=13;
        Setup.Content=L(setupCopied?"再次复制接入说明":"首次接入 · 复制给 Muse");
        RoomSetup.Content=L(setupCopied?"恢复陪听":"首次设置");
        RoomSetup.Visibility=setupCopied&&open?Visibility.Collapsed:Visibility.Visible;
        Setup.ToolTip=L("复制完整接入说明，发到原聊天一次即可。已有任务会优先更新。");
        RoomSetup.ToolTip=setupCopied?L("恢复本机共享，继续使用原来的陪听任务。"):Setup.ToolTip;
        Link.Content=L(auto?(open?"暂停本次陪听":"恢复陪听"):(open?"停止桌面共享":"开始桌面共享"));
        Link.ToolTip=L(open?"停止更新并关闭本次信箱，未回复的留言会被移除。":
            auto?"恢复本机共享，继续使用原来的陪听任务。":"手动共享播放信息和所选内容，一小时后自动停止。");
        ChatHelp.Text=L(!setupCopied?"只需发一次，接入聊天并设置每 2 分钟检查一次。":open?"等待下次查看":"点两侧头像换照片，接入聊天后就能留言。");
        if(!open)Detail.Text=L(auto?"自动陪听期间关闭软件或停止共享即可暂停。再次启动会自动恢复。":
            setupCopied?"更新专用文件夹，供桌面 Muse 按需读取。无需域名、密钥或公网连接器。":"只需发一次，接入聊天并设置每 2 分钟检查一次。");
    }
}
