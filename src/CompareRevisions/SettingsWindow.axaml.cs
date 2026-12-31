using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using CompareRevisions.Core;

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
        UpdateLanguageStatus();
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

    private async void OpenLanguagesClick(object? sender,RoutedEventArgs args)
    {
        var path=LocalSettings.LanguageDirectory;
        try
        {
            Strings.CreateTemplate(path);
            var folder=await StorageProvider.TryGetFolderFromPathAsync(path);
            if (folder==null || !await Launcher.LaunchFileAsync(folder)) LanguageStatus.Text=T("CannotOpen",path);
        }
        catch(Exception e) { LanguageStatus.Text=e.Message; }
    }

    private void UpdateLanguageStatus(bool reloaded=false)
    {
        var custom = Strings.Languages.Where(code=>!Strings.IsBuiltIn(code))
            .Order(StringComparer.Ordinal).Select(code=>$"{Strings.NativeName(code)} ({code})");
        var added = string.Join(", ",custom);
        LanguageStatus.Text = (reloaded ? "✓ " : "") + Strings.LanguageFile +
            $"   ·   {T("Language")} {Strings.Languages.Count()}" +
            (added.Length == 0 ? "" : "\n+ " + added);
        LanguageErrors.IsVisible = Strings.TranslationErrors.Count > 0;
        LanguageErrors.Text = T("InvalidLanguage", string.Join(", ", Strings.TranslationErrors));
    }

    private void ReloadClick(object? sender,RoutedEventArgs args)
    {
        if (Owner is not MainWindow main) return;
        main.ReloadLanguages();
        UpdateLanguageStatus(true);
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
