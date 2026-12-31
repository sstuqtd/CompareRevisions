using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace CompareRevisions;

/// <summary>Animate a visual copy only. The real inputs have already been swapped.</summary>
internal sealed class SwapMotion
{
    private Action? _stop;
    public void Stop() => _stop?.Invoke();

    public void Play(Canvas surface,Control left,Control right,long? oldA,long? oldB)
    {
        Stop();
        if (left.TranslatePoint(default,surface) is not { } from ||
            right.TranslatePoint(default,surface) is not { } to || left.Bounds.Width<=0) return;
        Border Make(Control box,long? value,IBrush ink,IBrush fill)
        {
            var card=new Border
            {
                Background=fill,BorderBrush=ink,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(6),
                Width=box.Bounds.Width,Height=Math.Min(28,box.Bounds.Height),
                Child=new TextBlock { Text=value.HasValue ? $"r{value}" : "—",Foreground=ink,FontWeight=FontWeight.SemiBold,
                    HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
                    TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(6,0) }
            };
            surface.Children.Add(card);
            return card;
        }
        var a=Make(left,oldA,Palette.ABlue,Palette.BlueLight);
        var b=Make(right,oldB,Palette.BTeal,Palette.GreenLight);
        var timer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(16) };
        var watch=Stopwatch.StartNew();
        left.Opacity=right.Opacity=0;
        _stop=()=>
        {
            timer.Stop();
            surface.Children.Clear();
            left.Opacity=right.Opacity=1;
            _stop=null;
        };
        void Draw()
        {
            double t=Math.Min(1,watch.Elapsed.TotalMilliseconds/240);
            double ease=(1-Math.Cos(t*Math.PI))*0.5;
            double shift=(to.X-from.X)*ease,arc=Math.Sin(t*Math.PI)*15;
            Canvas.SetLeft(a,from.X+shift);
            Canvas.SetLeft(b,to.X-shift);
            Canvas.SetTop(a,from.Y+(left.Bounds.Height-a.Height)/2-arc);
            Canvas.SetTop(b,to.Y+(right.Bounds.Height-b.Height)/2+arc);
            if (t>=1) Stop();
        }
        timer.Tick+=(_,_)=>Draw();
        Draw();
        timer.Start();
    }
}
