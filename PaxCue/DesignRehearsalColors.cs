#if !MAC
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Studio.Core;

namespace PresenterStudio;

public partial class MainWindow
{
    // Check the saved image of each control, not just its data or WPF brush. A selection
    // template, overlay or disabled state can hide a perfectly correct property value.
    void RecordArrangementColors(string name,Window window)
    {
        var model=stripModel??throw new InvalidOperationException("Expected an expanded arrangement.");
        var root=(FrameworkElement)VisualTreeHelper.GetChild(window,0);
        var directory=VerificationFiles.Folder;
        using var file=File.OpenRead(Path.Combine(directory,name+".png"));
        var image=new FormatConvertedBitmap(BitmapFrame.Create(file),PixelFormats.Bgra32,null,0);
        var path=Path.Combine(directory,"group-colors.tsv");
        bool exists=File.Exists(path);
        using var table=new StreamWriter(path,append:true);
        if(!exists)table.WriteLine("View\tRole\tGroup\tSource\tMatchingPixels\tLeft\tTop\tWidth\tHeight");
        void Sample(FrameworkElement element,string role,string group,string color,int footer=0)
        {
            Rect box=element.TransformToAncestor(root).TransformBounds(new Rect(element.RenderSize));
            if(footer>0)box=new Rect(box.X,box.Bottom-footer,box.Width,footer);
            box.Intersect(new Rect(0,0,image.PixelWidth,image.PixelHeight));
            if(box.IsEmpty||box.Width<5||box.Height<5)
                throw new InvalidOperationException("The "+role+" sample is outside the window.");
            var rect=new Int32Rect((int)box.Left,(int)box.Top,(int)box.Width,(int)box.Height);
            var pixels=new byte[rect.Width*rect.Height*4];
            image.CopyPixels(rect,pixels,rect.Width*4,0);
            Color ink=Ui.C(color).Color;
            int exact=0;
            for(int i=0;i<pixels.Length;i+=4)
                if(pixels[i]==ink.B&&pixels[i+1]==ink.G&&pixels[i+2]==ink.R&&pixels[i+3]==255)exact++;
            table.WriteLine($"{name}\t{role}\t{group}\t{color}\t{exact}\t{rect.X}\t{rect.Y}\t{rect.Width}\t{rect.Height}");
        }
        var groups=model.Song.Groups.ToDictionary(g=>g.Id);
        if(window==this)
        {
            foreach(var add in groupChoices.Children.OfType<Button>())
            {
                var group=groups[((OrderOffer)add.Tag).Group];
                Sample(add,"Add",group.Name,group.Color);
            }
            foreach(var (at,chip,_) in orderCells)
            {
                var group=groups[model.Order[at]];
                Sample(chip,"Visit "+(at+1),group.Name,group.Color);
            }
            foreach(var i in new[]{engine.Cursor,engine.NextIndex})
            {
                var slide=engine.Sequence[i];
                Sample(cueCards[i],i==engine.Cursor?"Live slide":"Next slide",slide.Section,slide.Color,25);
            }
#if !PAX_CLASSIC
            var current=engine.Sequence[engine.Cursor];
            var upcoming=engine.Sequence[engine.NextIndex];
            Sample(currentColor,"Live transport",current.Section,current.Color);
            Sample(upcomingColor,"Next transport",upcoming.Section,upcoming.Color);
            Sample(nextSectionMark!,"Next preview",upcoming.Section,upcoming.Color);
#endif
        }
        else
        {
            var chips=Within<Button>(window).ToArray();
            for(int i=0;i<model.Order.Length;i++)
            {
                var group=groups[model.Order[i]];
                var chip=chips.Single(b=>AutomationProperties.GetName(b)==$"{i+1}. {group.Name}");
                Sample(chip,"Editor "+(i+1),group.Name,group.Color);
            }
        }
    }
}
#endif
