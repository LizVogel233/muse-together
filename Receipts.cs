using System.IO;
using System.Windows;
using System.Windows.Media;

namespace MuseTogether;

internal enum Presence { Off, Waiting, Recent, Missing, Unconfirmed }

public partial class MainWindow
{
    internal const long ReceiptTimeout=DesktopFeed.ReceiptMinutes*60000L;
    bool hasReceipts;
    long? lastReceipt;
    DateTimeOffset? receiptTime;
    long laterUntil, copiedUntil;
    bool recoveryAction;
    bool showNotice;
    void ChatSpaceChanged(object sender,SizeChangedEventArgs e)=>FitNotice(e.NewSize.Height);
    void FitNotice(double height)
    {
        // Keep the inline recovery button, but don't cover the messages on short windows.
        ReceiptNotice.Visibility=showNotice && height>=212?Visibility.Visible:Visibility.Collapsed;
    }
    static readonly Brush[] lights=[
        Brushes.LightGray,Brushes.Gold,Brushes.MediumSpringGreen,Brushes.DarkOrange,Brushes.SandyBrown
    ];

    internal static Presence PresenceAt(bool open,bool known,long started,long? heard,long now)
    {
        if(!open)return Presence.Off;
        if(heard.HasValue && now-heard.Value<ReceiptTimeout)return Presence.Recent;
        if(!heard.HasValue && now-started<ReceiptTimeout)return Presence.Waiting;
        return known?Presence.Missing:Presence.Unconfirmed;
    }
    void CheckReceipt(long now)
    {
        if(desktop==null)return;
        bool rotated=false;
        try
        {
            rotated=desktop.TakeReceipt(out var stamp);
            if(stamp.HasValue)
            {
                receiptTime=stamp;
                lastReceipt=now-(long)Math.Max(0,(DateTimeOffset.UtcNow-stamp.Value).TotalMilliseconds);
                laterUntil=copiedUntil=0;
                SetupNotice.Visibility=Visibility.Collapsed;
                if(!hasReceipts){hasReceipts=true;SaveSession();}
            }
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        {
            // A temporarily locked receipt must not prevent real messages being processed.
        }
        if(rotated)RefreshFeed();
    }
    void LaterClick(object sender,RoutedEventArgs e)
    {
        long now=Environment.TickCount64;
        laterUntil=now+600000;
        DrawPresence(now);
    }
    void ResetPresence()
    {
        lastReceipt=null;receiptTime=null;laterUntil=copiedUntil=0;
        DrawPresence(Environment.TickCount64);
    }
    internal void DrawPresence(long now)
    {
        var state=PresenceAt(desktop!=null,hasReceipts,connectTime,lastReceipt,now);
        bool missing=state is Presence.Missing or Presence.Unconfirmed;
        bool overdue=awaiting.Values.Any(p=>now-p.Since>=(setupCopied?ReceiptTimeout:30000));
        bool upgrade=desktop!=null && !hasReceipts && setupCopied;
        recoveryAction=setupCopied && (missing || upgrade);
        string shortLabel=L(state switch{
            Presence.Off=>"仅本机",Presence.Waiting=>"等待回执",Presence.Recent=>"正在陪听",
            Presence.Missing=>"陪听待确认",_=>"未收到回执"});
        string details=state switch{
            Presence.Off=>L("仅本机"),
            Presence.Waiting=>L("等待 Muse 读取本次共享。"),
            Presence.Recent=>Texts.Format("最近回执 {0} · 不代表已回复留言。",receiptTime!.Value.ToLocalTime().ToString("HH:mm:ss")),
            Presence.Missing=>Texts.Format("{0} 分钟未收到回执，任务可能暂停或延迟。复制恢复说明，发到 Muse 原聊天。",DesktopFeed.ReceiptMinutes),
            _=>L("尚未收到回执。旧版任务需更新一次，请复制说明发到 Muse 原聊天。")
        };
        ChatLight.Fill=lights[(int)state];
        ChatState.Text=shortLabel+(awaiting.Count==0?"":" · "+awaiting.Count+" "+L("等待回复"));
        ChatLight.ToolTip=details+(awaiting.Count==0?"":"\n"+awaiting.Count+" · "+L("等待回复"));
        Nudge.Visibility=desktop!=null && (overdue || recoveryAction)?Visibility.Visible:Visibility.Collapsed;
        Nudge.Content=L(recoveryAction?(upgrade?"启用回执":"恢复陪听"):"复制提醒");
        Nudge.ToolTip=L(recoveryAction?"复制接入说明，在 Muse 原聊天发送，检查并启用原任务。":"把提醒粘贴到 Muse 原聊天，请她检查本机留言。");
        ReceiptLater.Content=L("稍后");
        ReceiptLater.ToolTip=L("收起提示十分钟，继续检查回执。");
        bool copied=now<copiedUntil;
        ReceiptHelp.Text=copied?L("已复制，请在 Muse 原聊天发送一次。"):
            overdue && !recoveryAction?L("还没收到回信。若 Muse 已停止查看，点「复制提醒」发到原聊天。"):details;
        showNotice=desktop!=null && now>=laterUntil && (copied || overdue || missing && setupCopied);
        FitNotice(ChatCard.ActualHeight);
    }
}
