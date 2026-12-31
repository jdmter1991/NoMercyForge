using Forge.Core;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace Forge.Gui;

public partial class RosterLists
{
    void AddCustom(object sender,RoutedEventArgs e){
        try{
            foreach(var pick in SavedRoster.LoadPersonalSlots()){
                var line=lines.FirstOrDefault(x=>x.Pick.Key==pick.Key);
                if(line==null)lines.Add(new Line(pick,true));else line.Selected=true;
            }
            Refresh();Rows.SelectedItem=lines.First(x=>x.Pick.Caw!=null);Rows.ScrollIntoView(Rows.SelectedItem);
            ScanTask=Discover();
        }catch(Exception ex){Warn(ex);}
    }
    void EditCustom(object sender,RoutedEventArgs e){
        if(Rows.SelectedItem is not Line line || line.Pick.Caw is not CustomFighter f){
            Warn(new InvalidDataException("Select a CAW row first. Use Add CAWs to include the personal list."));return;
        }
        try{
            var row=line.Pick;
            var disc=verified.GetValueOrDefault(Paths().GetValueOrDefault(row.Disc,""));
            if(row.Disc!="Backlash" && disc.Source==null)throw new InvalidDataException("Scan the SYM image first.");
            var panel=new StackPanel{Margin=new Thickness(16)};
            var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
            var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
            var root=new DockPanel{Margin=new Thickness(10)};
            DockPanel.SetDock(buttons,Dock.Bottom);root.Children.Add(buttons);
            var image=new Image{Width=380,Stretch=System.Windows.Media.Stretch.Uniform};
            DockPanel.SetDock(image,Dock.Left);root.Children.Add(image);
            panel.Children.Add(new TextBlock{Text=$"CAW {f.Slot:00}   /   Backlash slot {f.SourceSlot}, Type {f.Type}",FontSize=18,Margin=new Thickness(0,0,0,12)});
            panel.Children.Add(grid);
            root.Children.Add(new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            var win=new Window{Owner=this,Title="Edit custom wrestler",Background=Background,Foreground=Foreground,
                Width=Math.Min(990,SystemParameters.WorkArea.Width),Height=Math.Min(780,SystemParameters.WorkArea.Height),
                WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=root};
            TextBox Box(string label,object value){
                var block=new StackPanel{Margin=new Thickness(4)};
                block.Children.Add(new TextBlock{Text=label});
                var input=new TextBox{Text=value.ToString(),Style=(Style)FindResource(typeof(TextBox))};
                block.Children.Add(input);grid.Children.Add(block);return input;
            }
            var name=Box("Display name",row.Name);var shortName=Box("Short name",f.Short);
            var height=Box("Height in inches",60+f.Height);var weight=Box("Weight in pounds",f.Pounds);
            var width=Box("Build %",f.Width);var skin=Box("Skin brightness %",f.Skin);
            var face=Box("SYM face",f.Face);var hair=Box("Hair (– for none)",f.Hair);
            var beard=Box("Beard (- for none)",f.Beard);var logo=Box("HCTP emblem (optional)",f.Logo??"");
            var top=Box("SYM shirt",f.Shirt);var tc=Box("Shirt RGB",f.TopColor);
            var pants=Box("SYM bottoms",f.Shorts);var bc=Box("Bottoms RGB",f.BottomColor);
            if(row.Disc=="Backlash"){
                for(int i=4;i<grid.Children.Count;i++)grid.Children[i].Visibility=Visibility.Collapsed;
                panel.Children.Add(new TextBlock{Text=row.Original==null?"Appearance built from the local Backlash ROM.":row.Original.PortraitRgba!=null?"Saved ring outfit and textured selection portrait.":"Legacy list with a base portrait.",TextWrapping=TextWrapping.Wrap});
            }
            var moves=f.Moves.Select(x=>x.ToArray()).ToArray();
            panel.Children.Add(new TextBlock{Text="Move slots 0–291   /   No Mercy ID and three flags per line",Margin=new Thickness(4,12,4,4)});
            var slots=new TextBox{Style=(Style)FindResource(typeof(TextBox)),Height=120,AcceptsReturn=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                Text=string.Join(Environment.NewLine,moves.Select((a,i)=>$"{i}  "+string.Join(" ",a)))};
            panel.Children.Add(slots);
            panel.Children.Add(new TextBlock{Text="Apply changes to this list, then use Save as… to keep a copy.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4,8,4,4)});
            ListPick Read(){
                string Code(TextBox b)=>b.Text.Trim().ToUpperInvariant().Replace('–','-');
                var values=slots.Text.Split('\n',StringSplitOptions.RemoveEmptyEntries).Select((s,i)=>{
                    var nums=s.Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
                    if(nums.Length!=5 || nums[0]!=i)throw new InvalidDataException("Check move slot "+i);
                    return nums[1..];
                }).ToArray();
                var updated=f with{Short=shortName.Text.Trim(),Height=int.Parse(height.Text)-60,Pounds=int.Parse(weight.Text),Width=int.Parse(width.Text),
                    Skin=int.Parse(skin.Text),Face=Code(face),Hair=Code(hair),Beard=Code(beard),Shirt=Code(top),TopColor=Code(tc),
                    Shorts=Code(pants),BottomColor=Code(bc),Logo=Code(logo)==""?null:Code(logo),Moves=values};
                var result=row with{Name=name.Text.Trim(),Caw=updated};updated.Validate(result);return result;
            }
            void Preview(bool apply){
                try{
                    var pick=Read();
                    if(pick.Disc=="Backlash" && pick.Original==null){
                        var rom=new BacklashRom(BacklashPath.Text.Trim(),gameMode?destination:target);
                        image.Source=Viewer.Pixels(rom.Resolve(pick).RingPortrait()!);
                    }else if(pick.Original?.RingPortrait() is { } icon)image.Source=Viewer.Pixels(icon);
                    else if(pick.Original is { } original){
                        var photo=original.Photo;
                        var pixels=new byte[64*64*4];
                        for(int i=0;i<4096;i++){
                            int index=(photo[32+i/2]>>(i%2==0?4:0))&15;
                            int rgba=(photo[2*index]<<8)|photo[2*index+1];
                            for(int k=0;k<3;k++)pixels[i*4+k]=(byte)(((rgba>>(1+5*k))&31)*255/31);
                            pixels[i*4+3]=(byte)((rgba&1)*255);
                        }
                        image.Source=System.Windows.Media.Imaging.BitmapSource.Create(64,64,96,96,System.Windows.Media.PixelFormats.Bgra32,null,pixels,256);
                    }else{
                        var asset=pick.Caw!.Build(disc.Source!,verified.GetValueOrDefault(Paths()["HCTP"]).Source);
                        image.Source=Viewer.Pixels(Portraits.Render(asset,640,false));
                    }
                    if(apply){
                        var replacement=new Line(pick,line.Selected);
                        lines[lines.IndexOf(line)]=replacement;Refresh();Rows.SelectedItem=replacement;
                        win.DialogResult=true;
                    }
                }catch(Exception ex){MessageBox.Show(win,ex.Message,"Check custom wrestler");}
            }
            void ActionButton(string title,Action click){
                var b=new Button{Content=title,Style=(Style)FindResource(typeof(Button))};
                b.Click+=(_,_)=>click();buttons.Children.Add(b);
            }
            ActionButton("Cancel",()=>win.Close());ActionButton("Preview",()=>Preview(false));ActionButton("Apply",()=>Preview(true));
            win.Loaded+=(_,_)=>Preview(false);win.ShowDialog();
        }catch(Exception ex){Warn(ex);}
    }
}
