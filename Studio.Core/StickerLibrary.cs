namespace Studio.Core;
public sealed record StickerTemplate(Guid Id,string Name,Scene Artwork){
 public bool Valid{get{try{Workspace.ValidateScene(Artwork);return Id!=Guid.Empty&&!string.IsNullOrWhiteSpace(Name)&&Name.Length<=100&&Artwork.Elements.Length is >=1 and <=25&&Artwork.Background=="#00000000"&&Artwork.BackgroundEffect==null&&Artwork.Elements.All(e=>(e.Type==ShapeType.Text||e.Type==ShapeType.Image||GraphicShapes.HasFill(e.Type))&&e.Binding=="None");}catch{return false;}}}
}
public static class StickerCatalog{
 static Element rect(double x,double y,double w,double h,string color,double radius=0)=>new(Guid.NewGuid(),ShapeType.Rectangle,"",x,y,w,h,color,Decoration:new Decoration(CornerRadius:radius));
 public static StickerTemplate[] Originals=>[
  new(Guid.Parse("b00be000-0000-4000-8000-000000000001"),"Accent rule",new("Accent rule",[rect(0,0,560,12,"#D6A852",5)])),
  new(Guid.Parse("b00be000-0000-4000-8000-000000000002"),"Modern section tag",new("Section tag",[rect(0,0,550,120,"#D0222F40",18),rect(0,0,12,120,"#4AA6CF",6),new(Guid.NewGuid(),ShapeType.Text,"ANNOUNCEMENT",38,18,490,84,"#FFFFFF",38,"Left",Bold:true)])),
  new(Guid.Parse("b00be000-0000-4000-8000-000000000003"),"Outline diamond",new("Diamond",[new(Guid.NewGuid(),ShapeType.Diamond,"",0,0,180,180,"#00000000",Decoration:new Decoration("#FFE5AB",6)),new(Guid.NewGuid(),ShapeType.Diamond,"",45,45,90,90,"#D6A852")])),
  new(Guid.Parse("b00be000-0000-4000-8000-000000000004"),"Soft blue label",new("Label",[new(Guid.NewGuid(),ShapeType.Rectangle,"",0,0,480,105,"#17394E",GradientEnd:"#296B82",Decoration:new Decoration(CornerRadius:30)),new(Guid.NewGuid(),ShapeType.Text,"WELCOME",16,10,448,85,"#FFFFFF",44,Bold:true)]))
  ,Make(5,"Cross",Path("M .38 0 L .62 0 L .62 .28 L 1 .28 L 1 .48 L .62 .48 L .62 1 L .38 1 L .38 .48 L 0 .48 L 0 .28 L .38 .28 Z",0,0,240,360,"#F4EBDD"))
  ,Make(6,"Heart",Path("M .5 .95 C .1 .65 0 .45 0 .28 C 0 .08 .15 0 .27 0 C .4 0 .48 .1 .5 .2 C .52 .1 .6 0 .73 0 C .85 0 1 .08 1 .28 C 1 .45 .9 .65 .5 .95 Z",0,0,320,300,"#D9614C"))
  ,Make(7,"Speech bubble",Path("M .1 0 L .9 0 C .97 0 1 .05 1 .13 L 1 .62 C 1 .7 .97 .75 .9 .75 L .42 .75 L .22 1 L .24 .75 L .1 .75 C .03 .75 0 .7 0 .62 L 0 .13 C 0 .05 .03 0 .1 0 Z",0,0,520,340,"#F4F4F6"))
  ,Make(8,"Check mark",Path("M .04 .55 L .36 .9 L .96 .1",0,0,260,210,"#00000000","#66D98A",34))
  ,Make(9,"Music note",Path("M .4 .15 L 1 0 L 1 .72 C 1 .86 .88 .92 .78 .92 C .68 .92 .62 .86 .62 .79 C .62 .7 .72 .63 .82 .64 L .86 .65 L .86 .27 L .54 .35 L .54 .8 C .54 .94 .4 1 .3 1 C .18 1 .1 .94 .1 .86 C .1 .77 .2 .7 .32 .71 L .4 .72 Z",0,0,260,320,"#F2B84B"))
  ,Make(10,"Place marker",Path("M .5 1 C .2 .62 0 .5 0 .3 C 0 .12 .2 0 .5 0 C .8 0 1 .12 1 .3 C 1 .5 .8 .62 .5 1 Z",0,0,220,320,"#D9614C"),new Element(Guid.NewGuid(),ShapeType.Ellipse,"",70,55,80,80,"#FFFFFF"))
  ,Make(11,"Curved arrow",Path("M 0 .9 C .1 .3 .5 .05 .92 .3 M .7 .1 L .95 .31 L .68 .52",0,0,420,260,"#00000000","#FFFFFF",16))
  ,Make(12,"Hand-drawn circle",Path("M .55 .05 C .2 0 0 .25 .02 .52 C .04 .85 .35 1 .6 .96 C .9 .9 1 .65 .97 .42 C .93 .15 .7 .02 .4 .1",0,0,520,260,"#00000000","#FFE45C",10))
  ,Make(13,"Underline stroke",Path("M 0 .5 C .3 .1 .6 .2 1 .3 C .7 .4 .4 .6 .25 .9",0,0,600,60,"#00000000","#FFE45C",10))
  ,Make(14,"Snowflake",[.. Enumerable.Range(0,3).Select(i=>Path("M .5 0 L .5 1 M .3 .1 L .5 .25 L .7 .1 M .3 .9 L .5 .75 L .7 .9",0,0,300,300,"#00000000","#DDF1FF",12) with{Rotation=i*60})])
  ,Make(15,"Christmas tree",new Element(Guid.NewGuid(),ShapeType.Rectangle,"",130,330,50,60,"#7A5234"),Path("M .5 0 L .76 .33 L .64 .33 L .88 .66 L .74 .66 L 1 1 L 0 1 L .26 .66 L .12 .66 L .36 .33 L .24 .33 Z",0,30,310,310,"#2F7D4F"),new Element(Guid.NewGuid(),ShapeType.Star,"",120,0,70,70,"#F2C94C"))
  ,Make(16,"Bethlehem star",Path("M .5 0 L .56 .34 L .72 .24 L .63 .38 L 1 .42 L .63 .47 L .72 .6 L .56 .5 L .5 1 L .44 .5 L .28 .6 L .37 .47 L 0 .42 L .37 .38 L .28 .24 L .44 .34 Z",0,0,260,420,"#FFE9AE"))
  ,Make(17,"Candle",new Element(Guid.NewGuid(),ShapeType.Rectangle,"",40,130,80,250,"#F4EBDD",Decoration:new Decoration(CornerRadius:8)),Path("M .5 0 C .8 .35 1 .55 1 .72 C 1 .9 .8 1 .5 1 C .2 1 0 .9 0 .72 C 0 .55 .2 .35 .5 0 Z",48,0,64,120,"#F2A53B"))
  ,Make(18,"Empty tomb",Path("M 0 1 C 0 .35 .2 0 .5 0 C .8 0 1 .35 1 1 Z",0,40,420,300,"#6C6A66"),Path("M 0 1 C 0 .35 .2 0 .5 0 C .8 0 1 .35 1 1 Z",90,140,200,200,"#FFF1C4"),new Element(Guid.NewGuid(),ShapeType.Ellipse,"",300,140,200,200,"#8D8A84"))
  ,Make(19,"Leaf",Path("M 0 1 C 0 .4 .3 0 1 0 C 1 .7 .6 1 0 1 Z",0,0,260,260,"#C9743A"),Path("M 0 1 C .3 .6 .55 .4 .85 .15",0,0,260,260,"#00000000","#F4EBDD",7))
  ,Make(20,"Balloon",Path("M .5 1 C .2 .8 0 .6 0 .38 C 0 .15 .2 0 .5 0 C .8 0 1 .15 1 .38 C 1 .6 .8 .8 .5 1 Z",0,0,200,250,"#5EB3FF"),Path("M .5 0 C .1 .3 .9 .6 .5 1",80,250,40,170,"#00000000","#DADAE0",5))
 ];
 static Element Path(string d,double x,double y,double w,double h,string color,string? line=null,double width=0)=>new(Guid.NewGuid(),ShapeType.Path,d,x,y,w,h,color,Decoration:line==null?null:new Decoration(line,width));
 static StickerTemplate Make(int n,string name,params Element[] parts)=>new(Guid.Parse("b00be000-0000-4000-8000-0000000000"+n.ToString("00")),name,new(name,parts));
 public static Element[] Instantiate(StickerTemplate t){
  if(!t.Valid)throw new InvalidDataException("Invalid reusable sticker");
  var objects=t.Artwork.Elements;double left=objects.Min(e=>e.X),top=objects.Min(e=>e.Y),w=objects.Max(e=>e.X+e.W)-left,h=objects.Max(e=>e.Y+e.H)-top;double s=Math.Min(1,Math.Min(1000/w,550/h));
  return ObjectGroups.Copy(objects).Select(e=>e with{Locked=false,X=960-w*s/2+(e.X-left)*s,Y=540-h*s/2+(e.Y-top)*s,W=e.W*s,H=e.H*s,Size=Math.Max(1,e.Size*s),Decoration=e.Decoration is Decoration d?d with{OutlineWidth=d.OutlineWidth*s,CornerRadius=d.CornerRadius*s,ShadowX=d.ShadowX*s,ShadowY=d.ShadowY*s,ShadowSoftness=d.ShadowSoftness*s}:null,TextStyles=e.TextStyles?.Select(span=>span with{Style=span.Style with{Size=span.Style.Size.HasValue?Math.Max(1,span.Style.Size.Value*s):null}}).ToArray()}).ToArray();
 }
}