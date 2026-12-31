using Avalonia.Controls;
using Avalonia.Interactivity;

namespace CompareRevisions;

internal sealed record SettingsChoice(bool Animation,bool Sound,int Volume,bool KeepOrder,bool ResetSize);

public partial class SettingsWindow : Window
{
    private readonly SwapMotion _motion=new();
    private long _a=124,_b=137;
    public SettingsWindow() : this(new LocalSettings()) { }

    internal SettingsWindow(LocalSettings current)
    {
        InitializeComponent();
        AnimationToggle.IsChecked=current.SwapAnimation;
        SoundToggle.IsChecked=current.SwapSound;
        Volume.Value=Math.Clamp(current.SoundVolume,0,100);
        KeepOrder.IsChecked=current.KeepRecentOrder;
        Volume.ValueChanged+=(_,_)=>UpdateVolume();
        SoundToggle.IsCheckedChanged+=(_,_)=>UpdateVolume();
        UpdateVolume();
        DemoA.Text=$"A   r{_a}";
        DemoB.Text=$"B   r{_b}";
        Closed+=(_,_)=>_motion.Stop();
    }

    private void UpdateVolume()
    {
        Volume.IsEnabled=SoundToggle.IsChecked==true;
        VolumeText.Text=$"{Volume.Value:0}%";
    }
    private async void PreviewClick(object? sender,RoutedEventArgs e)
    {
        _motion.Stop();
        if (AnimationToggle.IsChecked==true) _motion.Play(DemoLayer,SampleLeft,SampleRight,_a,_b);
        (_a,_b)=(_b,_a);
        DemoA.Text=$"A   r{_a}";
        DemoB.Text=$"B   r{_b}";
        PreviewHint.Text=T("PreviewHint");
        PreviewHint.Foreground=Palette.Gray;
        if (SoundToggle.IsChecked==true && !await SwapAudio.PlayAsync((int)Volume.Value))
        {
            PreviewHint.Text=T("SoundFailed");
            PreviewHint.Foreground=Palette.Red;
        }
    }
    private void SaveClick(object? sender,RoutedEventArgs e) => Close(new SettingsChoice(
        AnimationToggle.IsChecked==true, SoundToggle.IsChecked==true,(int)Volume.Value,
        KeepOrder.IsChecked==true,ResetSize.IsChecked==true));
    private void CancelClick(object? sender,RoutedEventArgs e) => Close();
}
