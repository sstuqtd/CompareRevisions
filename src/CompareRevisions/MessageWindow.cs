using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace CompareRevisions;

internal sealed class MessageWindow : Window
{
    private MessageWindow(string title,string detail,bool error)
    {
        Title = "CompareRevisions";
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Width=600;
        Height=330;
        MinWidth=410;
        MinHeight=240;
        ShowInTaskbar=false;
        Background=Brushes.White;
        var host = new Grid { RowDefinitions=new("Auto,*,Auto"),Margin=new Thickness(22),RowSpacing=14 };
        var heading = new TextBlock
        {
            Text=title,FontWeight=FontWeight.SemiBold,FontSize=17,TextWrapping=TextWrapping.Wrap,
            Foreground=error ? Palette.Red : Brush.Parse("#213457")
        };
        var text = new TextBox
        {
            Text=detail, IsReadOnly=true, TextWrapping=TextWrapping.Wrap, AcceptsReturn=true,
            VerticalContentAlignment=VerticalAlignment.Top, Padding=new Thickness(12),
            Background=Brush.Parse("#F5F8FC"), BorderThickness=new Thickness(0)
        };
        var close = new Button { Content=T("Close"), IsCancel=true, IsDefault=true,MinWidth=86, HorizontalAlignment=HorizontalAlignment.Right };
        close.Classes.Add("primary");
        close.Click+=(_,_)=>Close();
        Grid.SetRow(text,1);
        Grid.SetRow(close,2);
        host.Children.Add(heading);
        host.Children.Add(text);
        host.Children.Add(close);
        Content=host;
    }

    public static Task ShowAsync(Window owner,string title,string detail,bool error=false) =>
        new MessageWindow(title,detail,error).ShowDialog(owner);
}
