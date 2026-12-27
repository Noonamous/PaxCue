using Studio.Core;
namespace PresenterStudio;
/// <summary>Original built-in looks. Fonts are ones that ship with Windows, and text contrast is checked by the tests.</summary>
public static class ThemeCatalog{
 public sealed record Entry(string Category,Theme Look);
 static readonly Decoration Soft=new(ShadowColor:"#80000000",ShadowX:4,ShadowY:6,ShadowSoftness:8),Glow=new(ShadowColor:"#E0000000",ShadowX:3,ShadowY:4,ShadowSoftness:14),Lifted=new(OutlineColor:"#B0000000",OutlineWidth:4,ShadowColor:"#A0000000",ShadowX:5,ShadowY:7,ShadowSoftness:8);
 static Entry E(string category,string name,string bg,string font,string color,double size,bool bold=false,bool italic=false,string align="Center",string? to=null,double angle=90,double vignette=0,BackgroundMotion motion=BackgroundMotion.Static,double period=24,Decoration? look=null,string? ink=null,bool clear=false)=>
  new(category,new(name,bg,font,color,size,align,bold,italic,ink,look,!clear,to!=null||vignette>0?new BackgroundEffect(to,angle,vignette,motion,period):null));
 public static readonly Entry[] All=[
  E("Lyrics","Clean white lyrics","#000000","Segoe UI","#FFFFFF",104,true),
  E("Lyrics","Quiet charcoal","#1B1C1F","Segoe UI","#F4F4F2",100),
  E("Lyrics","Warm sanctuary","#19130E","Georgia","#F9E7C4",100,look:new(ShadowColor:"#80000000",ShadowX:8,ShadowY:8,ShadowSoftness:7)),
  E("Lyrics","Midnight blue","#0A1326","Segoe UI","#FFFFFF",102,true,to:"#1D3B6B",look:Soft),
  E("Lyrics","Deep forest","#0C1C16","Candara","#EEF5E9",106,to:"#1F4A3A",look:Soft),
  E("Lyrics","Evening plum","#1B1026","Trebuchet MS","#F8EEFF",98,to:"#4A2A5E",look:Soft),
  E("Lyrics","Copper glow","#1C0F0A","Constantia","#FFEBD6",102,to:"#6B3218",angle:60,look:Soft),
  E("Lyrics","Slow tide","#06202B","Segoe UI","#F1FBFF",102,true,to:"#14586B",motion:BackgroundMotion.Drift,period:30,look:Soft),
  E("Lyrics","Breathing dusk","#1A1430","Corbel","#FFF3E8",104,true,to:"#5B3350",motion:BackgroundMotion.Pulse,period:28,look:Soft),
  E("Lyrics","Large and plain","#000000","Verdana","#FFFFFF",116,true),
  E("Over video","Lyrics over media","#00000000","Segoe UI","#FFFFFF",108,true,look:new("#B0000000",5,"#B0000000",6,8,8),clear:true),
  E("Over video","Soft shadow","#00000000","Segoe UI","#FFFFFF",104,look:Glow,clear:true),
  E("Over video","Serif over video","#00000000","Georgia","#FFFFFF",100,look:Glow,clear:true),
  E("Over video","Lower lines","#00000000","Segoe UI","#FFFFFF",76,true,look:Lifted with{Vertical="Bottom"},clear:true),
  E("Over video","Golden over video","#00000000","Trebuchet MS","#FFE3A1",102,true,look:Lifted,clear:true),
  E("Over video","Bold outline","#00000000","Verdana","#FFFFFF",100,true,look:new("#FF000000",9),clear:true),
  E("Reading","Light reading","#F1F0EA","Georgia","#1D2227",88,align:"Left",look:new(Vertical:"Top",LineSpacing:1.3)),
  E("Reading","Dark reading","#15171A","Georgia","#EDE9DF",82,align:"Left",look:new(LineSpacing:1.35)),
  E("Reading","Scripture parchment","#EFE3C8","Palatino Linotype","#33261A",84,look:new(LineSpacing:1.3),vignette:.18),
  E("Reading","Scripture navy","#101B2F","Palatino Linotype","#F3E9D2",84,look:new(LineSpacing:1.3)),
  E("Reading","Italic verse","#20242A","Constantia","#F6F1E7",86,italic:true,look:new(LineSpacing:1.3)),
  E("Reading","High contrast reading","#FFFFFF","Verdana","#000000",78,align:"Left",look:new(LineSpacing:1.35)),
  E("Sermon","Sermon slate","#23282E","Segoe UI","#FFFFFF",92,true,align:"Left"),
  E("Sermon","Sermon white","#FAFAF8","Segoe UI","#20242A",90,true,align:"Left"),
  E("Sermon","Big idea","#A33A1E","Bahnschrift","#FFFFFF",132,true,align:"Left"),
  E("Sermon","Teal notes","#0E3B3F","Corbel","#EAF7F4",92,align:"Left",look:new(LineSpacing:1.25)),
  E("Sermon","Sand and ink","#D9C8A9","Cambria","#26211A",94,true,align:"Left"),
  E("Sermon","Quote","#2B2430","Georgia","#F5E9F0",88,italic:true,look:new(LineSpacing:1.3)),
  E("Seasons","Christmas evergreen","#0B2A1C","Constantia","#FFF4DC",102,to:"#174A32",look:Soft),
  E("Seasons","Christmas red","#5A0F16","Georgia","#FFF3E2",102,to:"#7E1A20",look:Soft),
  E("Seasons","Silent night","#050B1C","Palatino Linotype","#E8F0FF",100,to:"#1B2F5C",vignette:.35,look:Soft),
  E("Seasons","Advent purple","#22103A","Constantia","#F7ECFF",100,to:"#47256B",look:Soft),
  E("Seasons","Good Friday","#0B0B0C","Georgia","#D9D3CB",92,look:new(LineSpacing:1.25),vignette:.5),
  E("Seasons","Easter morning","#FFF1CF","Candara","#4A2B12",106,true,to:"#FBD3A6"),
  E("Seasons","Harvest","#3A1E0B","Cambria","#FFEBC7",102,true,to:"#7A4514",look:Soft),
  E("Seasons","Spring green","#E6F1DC","Corbel","#1E3A20",104,true,to:"#C5DEB0"),
  E("Youth and kids","Neon night","#0A0A12","Bahnschrift","#7DF9FF",112,true,look:new(ShadowColor:"#9000B7FF",ShadowSoftness:20)),
  E("Youth and kids","Hot coral","#C2301F","Verdana","#FFFFFF",108,true),
  E("Youth and kids","Electric violet","#2A0E5E","Bahnschrift","#FFFFFF",112,true,to:"#6420B8",motion:BackgroundMotion.Drift,period:16),
  E("Youth and kids","Sunshine","#FFD23F","Trebuchet MS","#2A1B00",108,true),
  E("Youth and kids","Poster","#F4EFE6","Impact","#17181A",136),
  E("Youth and kids","Handwritten","#1F3140","Segoe Print","#FFF8E7",88,true),
  E("Announcements","Notice blue","#17466E","Segoe UI","#FFFFFF",92,true),
  E("Announcements","Notice cream","#F6EEDD","Trebuchet MS","#2B2A27",92,true),
  E("Announcements","Countdown","#0E0F11","Bahnschrift","#FFB454",180,true),
  E("Announcements","Welcome green","#1E4D3A","Candara","#FFFBEF",120,true)];
}
