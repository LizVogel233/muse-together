using System.Windows.Controls;
using System.Windows.Media;
namespace MuseTogether;

public partial class CatFace:UserControl
{
    internal static readonly Dictionary<string,string[]> Colors=new()
    {
        ["杏仁"]=["#FFF1DD","#F4C598","#DCC6FF","#A789E2","#F5C6A7"],
        ["蓝莓"]=["#D8D8FF","#9995DF","#9DE8EE","#609CCB","#897FCA"],
        ["薄荷"]=["#CFF6E4","#79C2AF","#F4D8AA","#DCA88B","#65B6AC"],
        ["草莓"]=["#FFE0EA","#F4A5BB","#FFF5D0","#FFA98A","#DE89AB"],
        ["蜜糖"]=["#FFE29A","#F5A35C","#BBD7FF","#809CCF","#D98D65"],
        ["月光"]=["#F5F6FF","#C1C3DF","#FFE6FB","#CC8CC1","#8792CA"]
    };
    public CatFace(){InitializeComponent();Paint("杏仁");}
    internal void Paint(string key)
    {
        var colors=Colors[key];
        string[] names=["Fur","Stripe","Headset","Rim"];
        for(int i=0;i<4;i++)Resources[names[i]]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[i]));
        Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[4]));
    }
}
