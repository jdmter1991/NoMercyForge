using Forge.Core;
using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Forge.Gui;

public partial class MoveReview:Window
{
    readonly Catalog source;
    readonly Entry entry;
    readonly string donor;
    readonly bool replace,hogan;
    bool updating=true;
    CpuLogic? edited;
    readonly ComboBox[] choices=new ComboBox[13];
    readonly int[] routes=[0,70,81,94,104,128,138,155,156,157,158,198,209,210,211,212,213,214,215,216,230,236,261,262];
    readonly string[] names=[
        "None","Front grapple","Rear grapple","Rebound grapple","Rebound counter","Front turnbuckle","Rear turnbuckle",
        "Head • face up","Head • face down","Legs • face up","Legs • face down","Running strike",
        "Head strike • 209","Head strike • 210","Running drop • 211","Running drop • 212",
        "Ground strike • 213","Ground strike • 214","Running strike • 215","Running strike • 216",
        "SPECIAL taunt","Ground grapple • 236","Diving move • 261","Diving move • 262"];
    public MoveReview(Catalog catalog,Entry wrestler,string baseId,bool upgrade)
    {
        Resources=Application.Current.MainWindow.Resources;
        InitializeComponent();
        source=catalog;entry=wrestler;donor=baseId;replace=upgrade;hogan=Package.IsHogan(entry);
        Wrestler.Text=entry.Name;
        Sub.Text=(upgrade?"Replace":"Add new")+"    /    "+(hogan?"Brisco and Patterson  ·  Jim Ross slot":baseId.Replace('_',' '))+"    /    "+entry.Id;
        var disc=SymMoveProfile.Read(source,entry);
        Disc.Text=disc!=null?$"Disc finishers   /   {disc.First.Name}   ·   {disc.Second.Name}":
            entry.ReplacementName!=null?"Modified slot. The original character’s moves are excluded.":"The source has no reviewed finisher labels.";
        Com.Text=disc?.CpuProfile is string code?"SOURCE   /   "+code:"NO MERCY";
        BuildFields();
        LoadStyle(catalog.Edits.Style(entry,upgrade));
    }

    void BuildFields(){
        void Add(int row,int column,int index,string label,params string[] values){
            while(Fields.RowDefinitions.Count<=row)Fields.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            var field=new StackPanel{Margin=new Thickness(0,7,0,0)};
            Grid.SetRow(field,row);Grid.SetColumn(field,column*2);
            field.Children.Add(new TextBlock{Text=label,FontSize=12,FontWeight=FontWeights.SemiBold,
                Foreground=(Brush)FindResource("quiet"),Margin=new Thickness(0,0,0,3)});
            var box=new ComboBox{ItemsSource=values,FontSize=13,MinHeight=29,Padding=new Thickness(7,4,7,4)};
            System.Windows.Automation.AutomationProperties.SetName(box,label);
            choices[index]=box;field.Children.Add(box);Fields.Children.Add(field);
            box.SelectionChanged+=FieldChanged;
        }
        Add(0,0,0,"Wrestling style","Power","Technical","Flying","Rough","Single-minded","Striker");
        Add(0,1,7,"Attack mix","Mostly strikes","More strikes","Balanced","More grapples","Mostly grapples");
        Add(1,0,1,"Early • standing","Strike","Grapple","Flying move");
        Add(1,1,2,"Early • grounded","Strike","Hold","Flying move");
        Add(2,0,4,"Late • standing","Strike","Grapple","Flying move","Set up finisher");
        Add(2,1,5,"Late • grounded","Strike","Hold","Flying move","Pick up opponent");
        Add(3,0,3,"First preference",names);
        Add(3,1,6,"Second preference",names);
        Add(4,0,8,"Against strikes","Strong","Normal","Weak");
        Add(4,1,9,"Against grapples","Strong","Normal","Weak");
        Add(5,0,10,"Aggression","Very aggressive","Aggressive","Balanced","Defensive","Very defensive");
        Add(5,1,11,"Outside the ring","Return to ring","Cautious","Balanced","Pursue","Dive");
        Add(6,0,12,"Taunts","Often","Normal","Rarely");
        var info=new TextBlock{Text="Changing a field switches to custom tendencies.",FontSize=12,
            Foreground=(Brush)FindResource("quiet"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,15,0,0)};
        Grid.SetRow(info,6);Grid.SetColumn(info,2);Fields.Children.Add(info);
    }

    void LoadStyle(PlayStyle style){
        updating=true;
        MapMoves.IsChecked=style.SourceMoves;
        edited=style.Custom;
        Mode.SelectedIndex=style.Custom!=null?2:style.SourceLogic?0:1;
        Special.SelectedIndex=style.BootLegDrop==false || source.LogicRom==null?1:0;
        updating=false;Refresh();
    }

    void Display(CpuLogic? cpu){
        var values=cpu?.Values();
        for(int i=0;i<choices.Length;i++)choices[i].SelectedIndex=values==null?-1:
            i is 3 or 6?Array.IndexOf(routes,values[i]):values[i];
    }
    CpuLogic Read()=>CpuLogic.FromValues(choices.Select((box,i)=>i is 3 or 6?routes[box.SelectedIndex]:box.SelectedIndex).ToArray());
    PlayStyle Current()=>new(MapMoves.IsChecked==true,Mode.SelectedIndex!=1,Mode.SelectedIndex==2?edited:null,
        hogan && source.LogicRom!=null?Special.SelectedIndex==0:null);

    void Changed(object sender,RoutedEventArgs e){if(!updating)Refresh();}
    void ModeChanged(object sender,SelectionChangedEventArgs e){
        if(updating)return;
        if(Mode.SelectedIndex==2 && edited==null && choices.All(x=>x.SelectedIndex>=0))edited=Read();
        Refresh();
    }
    void FieldChanged(object sender,SelectionChangedEventArgs e){
        if(updating || choices.Any(x=>x.SelectedIndex<0))return;
        edited=Read();updating=true;Mode.SelectedIndex=2;updating=false;Refresh();
    }
    void Refresh(){
        updating=true;
        try{
            var plan=FightPlan.Review(source,entry,donor,replace,Current());
            bool ready=source.LogicRom!=null;
            bool mapped=plan.Options.SourceMoves && plan.Moves.Overrides>0;
            MapMoves.IsEnabled=plan.Moves.Overrides>0;
            MapMoves.Content=MapMoves.IsEnabled?"Use mapped No Mercy moves and taunts":"Inherit the No Mercy moveset";
            Count.Text=plan.ChainActive?$"{Unm.HoganOverrideCount} SLOTS   +   {plan.Moves.Overrides-Unm.HoganOverrideCount} LINKS":mapped?$"{plan.Moves.Overrides} SLOTS":"BASE";
            RomState.Text=ready?"VERIFIED   /   USA REV 1":"NO MERCY ROM";
            RomState.Foreground=(Brush)FindResource(ready?"quiet":"accent");
            RomFile.Text=ready?Path.GetFileName(source.LogicRom):"Choose a ROM to enable CPU settings";
            RomFile.ToolTip=source.LogicRom;
            Chain.IsEnabled=ready;
            SpecialCard.Visibility=hogan && mapped?Visibility.Visible:Visibility.Collapsed;
            Hint.Text=plan.ChainActive?
                "During SPECIAL, grapple with A and press C-Down to whip. Flick the stick as they rebound for the boot, ear cup and running leg drop. A strong front grapple also works.":
                ready?"Hold A for a strong front grapple during SPECIAL, then flick the stick. Strong Lariat deals 45 base damage.":
                    "Select your No Mercy USA Rev 1 ROM to unlock Big Boot → Leg Drop.";
            Details.Children.Clear();
            if(!mapped)Line("This export keeps the selected base’s moves and taunts.");
            if(!mapped && MapMoves.IsEnabled)Line("Available with mapped moves",true);
            foreach(string text in plan.Moves.Report.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)){
                if(hogan && mapped && text.StartsWith("Front SPECIAL"))continue;
                Line(text);
            }
            if(plan.ChainActive)Line("The finisher travels with Hogan’s folder. All animations come from your own No Mercy ROM.",true);
            Fields.IsEnabled=plan.CanWriteLogic;
            ((ComboBoxItem)Mode.Items[2]).IsEnabled=plan.CanWriteLogic;
            if(Mode.SelectedIndex==2)edited??=plan.Suggested;
            Display(Mode.SelectedIndex switch{0=>plan.Suggested,1=>plan.Stock,_=>edited});
            Why.Text=plan.Summary;
            Accept.IsEnabled=Mode.SelectedIndex!=2 || (edited!=null && plan.CanWriteLogic);
            Priority.Text=plan.CanWriteLogic?"The CPU reads the first nonzero preference. Choose None in the first field to use the second. Match conditions still affect its decisions.":
                "Without a verified ROM and a stock base, the game uses the inherited CPU settings.";
            Note.Text="Applies to this wrestler in the current session. "+(replace?"The No Mercy identity is preserved.":"Each outfit shares this setup.");
        }finally{updating=false;}
    }
    void Line(string text,bool accent=false){
        Details.Children.Add(new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,FontSize=13,LineHeight=19,
            Foreground=accent?Brushes.Aquamarine:Brushes.AliceBlue,Margin=new Thickness(0,0,0,9)});
    }
    void PickRom(object sender,RoutedEventArgs e){
        var picker=new OpenFileDialog{Title="Choose WWF No Mercy (USA) (Rev 1)",Filter="No Mercy ROM|*.z64;*.n64;*.v64"};
        if(picker.ShowDialog(this)!=true)return;
        try{
            bool enable=source.LogicRom==null;
            source.UseLogicRom(picker.FileName);
            if(enable && hogan)Special.SelectedIndex=0;
            Refresh();
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"No Mercy ROM",MessageBoxButton.OK,MessageBoxImage.Warning);}
    }
    void Reset(object sender,RoutedEventArgs e){
        bool use=!replace || source.Edits.UseSourceOnMatches || SharedSlots.HasStyle(entry);
        LoadStyle(new(use,use && !source.Edits.InheritCpu,null,source.Edits.BootLegDrop));
    }
    void Apply(object sender,RoutedEventArgs e){
        try{
            var options=Current();
            source.Edits.SetStyle(entry,replace,options);
            DialogResult=true;
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"Moves and CPU",MessageBoxButton.OK,MessageBoxImage.Warning);}
    }
}
