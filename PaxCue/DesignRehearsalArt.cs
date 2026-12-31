#if !MAC
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Studio.Core;

namespace PresenterStudio;

/// <summary>
/// Original, deterministic scenery for the rehearsal. Each painting is embedded once in
/// the saved show through the same Living picture store a regular slide uses.
/// </summary>
internal static class RehearsalScenery
{
    const int Width=1920,Height=1080;
    static readonly Rect Frame=new(0,0,Width,Height);

    static LinearGradientBrush Sky(params (double Position,string Tint)[] stops)
    {
        var brush=new LinearGradientBrush{StartPoint=new(.5,0),EndPoint=new(.5,1)};
        foreach(var (position,tint) in stops)brush.GradientStops.Add(new(Ui.C(tint).Color,position));
        return brush;
    }

    // Midpoint displacement supplies one continuous mountain profile, including its fine detail.
    static double[] Ridge(Random random,int layer,int hour)
    {
        var points=new double[Width+1];
        double horizon=565+layer*75;
        void Split(int start,int end,double swing)
        {
            if(end-start<2)return;
            int mid=(start+end)/2;
            points[mid]=(points[start]+points[end])*.5+(random.NextDouble()-.5)*swing;
            Split(start,mid,swing*.60);
            Split(mid,end,swing*.60);
        }
        Split(0,Width,235);
        for(int i=0;i<=Width;i++)
        {
            double u=(double)i/Width;
            points[i]+=horizon+135*Math.Sin(Math.PI*u)-90*Math.Pow(Math.Abs(2*u-1),1.6)
                +42*Math.Sin(7*u+1.68*layer+hour*4.4)+20*Math.Sin(18*u+layer*8.1+hour);
        }
        return points;
    }

    static void PaintRidge(DrawingContext d,double[] path,Brush brush)
    {
        var shape=new StreamGeometry();
        using(var line=shape.Open())
        {
            line.BeginFigure(new(0,Height),true,true);
            for(int x=0;x<=Width;x++)line.LineTo(new(x,path[x]),true,false);
            line.LineTo(new(Width,Height),true,false);
        }
        shape.Freeze();
        d.DrawGeometry(brush,null,shape);
    }

    static void Draw(DrawingContext d,int hour)
    {
        var random=new Random(128+hour);
        bool dawn=hour==1,evening=hour==2;
        var sky=hour switch
        {
            1=>Sky((0,"#15223B"),(.4,"#545574"),(.68,"#E09F83"),(.81,"#FFD39E"),(1,"#614351")),
            2=>Sky((0,"#0C1923"),(.4,"#23515F"),(.74,"#8FAFA6"),(1,"#1F5057")),
            _=>Sky((0,"#070D20"),(.44,"#203862"),(.69,"#6B91BA"),(.82,"#EAB9A3"),(1,"#142137"))
        };
        d.DrawRectangle(sky,null,Frame);
        var moon=new Point(evening?397:dawn?1372:1516,dawn?201:237);
        int radius=dawn?103:76;
        var halo=new RadialGradientBrush(Ui.C(dawn?"#4DFFBD7C":"#39ABCAFA").Color,Colors.Transparent);
        d.DrawEllipse(halo,null,moon,460,460);
        var star=Ui.C("#BCCEE7FE");
        for(int i=0;i<(dawn?50:580);i++)
        {
            double size=.28+.95*Math.Pow(random.NextDouble(),2);
            d.DrawEllipse(star,null,new(random.NextDouble()*Width,530*Math.Pow(random.NextDouble(),1.38)),size,size);
        }
        d.DrawEllipse(Ui.C(dawn?"#FFE8B6":"#F8F6E6"),null,moon,radius,radius);
        string[] colors=hour switch{
            1=>["#9A7482","#725F78","#514D69","#303552","#1F2B46","#101D35","#091423"],
            2=>["#507887","#3D6672","#2C555E","#193D4D","#102D3B","#0A202C","#061820"],
            _=>["#536F98","#3B597E","#2C4769","#1A3355","#122441","#0A192D","#060F20"]};
        for(int layer=0;layer<5;layer++)
        {
            var h=Ridge(random,layer,hour);
            if(layer>=3)
                for(int x=0;x<h.Length;x++)h[x]-=random.NextDouble()*4;
            PaintRidge(d,h,Sky((.32,colors[layer+1]),(.71,colors[layer]),(.90,colors[layer+1])));
        }
        // A lake, broken reflections, and a pair of wooded headlands.
        const int water=827;
        d.DrawRectangle(Sky((0,colors[1]),(.3,colors[3]),(1,colors[5])),null,new(0,water,Width,Height-water));
        var glint=Ui.C(dawn?"#66FFDCA9":"#609BC9EC");
        var ripples=Ui.C("#336B91AA");
        for(int i=0;i<950;i++)
        {
            double t=random.NextDouble(),spread=30+160*t,w=2+random.NextDouble()*42;
            double x=i%4==0?moon.X+(random.NextDouble()-.5)*spread:random.NextDouble()*Width;
            d.DrawRectangle(i%4==0?glint:ripples,null,new(x,water+t*(Height-water),w,.4+t*1.2));
        }
        for(int bank=0;bank<2;bank++)
        {
            double[] profile=Ridge(random,bank+3,hour);
            for(int x=0;x<=Width;x++)
            {
                double u=(double)x/Width;
                profile[x]=649+bank*135+Math.Min(u,1-u)*1360+profile[x]*.08
                    +Math.Sin(16*u+bank*9)*28-14*random.NextDouble();
            }
            PaintRidge(d,profile,Ui.C(colors[bank+5]));
        }
    }

    internal static LivingDesign Make(string name,int hour)
    {
        var visual=new DrawingVisual();
        using(var context=visual.RenderOpen())Draw(context,hour);
        var image=new RenderTargetBitmap(Width,Height,96,96,PixelFormats.Pbgra32);
        image.Render(visual);
        var jpeg=new JpegBitmapEncoder{QualityLevel=94};
        jpeg.Frames.Add(BitmapFrame.Create(image));
        using var bytes=new MemoryStream();
        jpeg.Save(bytes);
        string picture=LivingPictures.Add(bytes.ToArray());
        var imageLayer=new LivingLayer(Guid.NewGuid(),LivingLayer.Photo,"#FFFFFF",1,0,.12,
            "Still",Blend:"Cover",Picture:picture);
        var mist=new LivingLayer(Guid.NewGuid(),"Mist",hour==1?"#E9AA94":"#719DC3",.095,.78,.12,"Flow");
        return new(Guid.NewGuid(),name,"Northbank","#07131F","#111C28",[imageLayer,mist]);
    }
}
#endif
