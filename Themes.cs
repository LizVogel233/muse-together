using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MuseTogether;

public partial class MainWindow
{
    // The record, cover and uploaded photos keep their original colors.
    record Theme(string Name,string Chrome,string Conversation,string Landscape,string Gradients);
    static readonly Theme[] themes=[
        new("星夜紫",
            "161627 F6F3FF 23233A 34334D 484360 47435F C1BED8 DED0FF CBB5FF 241E3D 6B6687 19192D 29424D B7F2E1 9DE5D1 F6F2FF",
            "4B3C6C F8F2FF 27484F D2FAF0 FCEBFF C9FAEE",
            "A37AAD 70528E 503C79 302852 3C3063",
            "453B84 9E7EC5 F599AD FFD3A8 EA9EAD 303F50 322F51"),
        new("奶油暖白",
            "F3EEE6 392F29 FFFCF6 F2E8DB EBDCCA E3D7C8 756456 815032 A05832 FFFFFF A8917C F8F3EC E3EDE5 305E51 548272 FFFDF8",
            "F5DFCA 57341F DFEDE5 274F44 FFF2E3 DEF5EC",
            "D8AB94 B88775 A37263 684F50 81615A",
            "B58584 E7B4A0 F9D1AC FFE8B9 F3BC99 E6EEE5 F4E8D8"),
        new("薄荷青",
            "E3F1EB 193C39 F8FFFB E0F1EB CFE7DF C5DFD6 4A6B65 216355 247464 F6FFFB 7BA99D ECF6F2 EAE8FD 594487 5C9284 F6FFFC",
            "DAEFE9 184D40 E9E5F9 443665 E4FAF1 EFEAFF",
            "89B6AB 64978E 4A7776 234A4C 37615E",
            "4E8E97 8BC5BD CBE7CF FFEAC6 E6CEB6 DFF3E9 ECE9FB"),
        new("蜜桃粉",
            "F9E9EA 472D39 FFF9F8 F9E6EB EFD5E1 EDCFDA 835B6A 914062 AB476D FFFFFF BD839C FCEFF3 F1E6FA 72448B 9774AF FFF9FB",
            "F8DBE4 662A41 ECE3FA 54356C FFF0EA F0E6FF",
            "DB91AB B67595 955F82 603D61 744972",
            "AE6492 E697B0 FFC1B6 FFDFB8 FDA594 FBE5E8 F0E4F7")
    ];
    static readonly string[] brushKeys=("Page Ink Card Control Hover Rule Muted AccentInk Accent OnAccent HandleColor Field Sea SeaInk Meter KnobColor "+
        "MineFill MineInk MuseFill MuseInk MyQuote MuseQuote Mountain Ridge Hill Forest Trees").Split(' ');
    int themeIndex;
    static Color Tint(string rgb)=>(Color)ColorConverter.ConvertFromString("#"+rgb);
    void ApplyTheme(int index)
    {
        themeIndex=index>=0 && index<themes.Length?index:0;
        var t=themes[themeIndex];
        string[] colors=(t.Chrome+" "+t.Conversation+" "+t.Landscape).Split(' ');
        for(int i=0;i<brushKeys.Length;i++)
            Resources[brushKeys[i]]=new SolidColorBrush(Tint(colors[i]));
        var gradients=t.Gradients.Split(' ');
        for(int i=0;i<gradients.Length;i++)Resources["Gradient"+i]=Tint(gradients[i]);
        RefreshThemeMenu();
    }
    void RefreshThemeMenu()
    {
        ThemeName.Text=L(themes[themeIndex].Name);
        Swatches.Children.Clear();
        for(int i=0;i<themes.Length;i++)
        {
            var theme=themes[i];
            string[] colors=theme.Gradients.Split(' ');
            var dot=new Ellipse{Width=21,Height=21,Fill=new LinearGradientBrush(
                Tint(colors[0]),Tint(colors[3]),55)};
            var ring=new Border{Width=29,Height=29,CornerRadius=new CornerRadius(15),
                BorderThickness=new Thickness(2),Child=dot};
            if(i==themeIndex)ring.SetResourceReference(Border.BorderBrushProperty,"Accent");
            var button=new Button{Content=ring,Background=Brushes.Transparent,Padding=new Thickness(1),
                Margin=new Thickness(3,0,0,0),Tag=i,ToolTip=Texts.Format("切换到{0}配色",L(theme.Name))};
            System.Windows.Automation.AutomationProperties.SetName(button,L(theme.Name));
            button.Click+=(_,_)=>{ApplyTheme((int)button.Tag);SaveSession();};
            Swatches.Children.Add(button);
        }
    }
}
