using Avalonia.Controls;
using Avalonia.Interactivity;
using CompareRevisions.Core;

namespace CompareRevisions;

public partial class OptionsWindow : Window
{
    private readonly CompareOptions _initial;
    private static readonly int[] EncodingIds = [0,-1,54936,950,932,949,1252,1251];
    public OptionsWindow() : this(CompareOptions.Default) { }
    public OptionsWindow(CompareOptions initial)
    {
        _initial = initial;
        InitializeComponent();
        SizeChanged += (_,e) => OptionsLayout.Classes.Set("compact",e.NewSize.Height<686);
        Opened += (_,_) =>
        {
            if (Screens.ScreenFromWindow(this) is { } screen)
                Height=Math.Min(Height,Math.Max(MinHeight,screen.WorkingArea.Height/screen.Scaling-48));
        };
        LegacyEncoding.ItemsSource = new[] { T("AutomaticEncoding"), T("StrictUnicode"),
            "GB18030 / GBK", "Big5", "Shift-JIS (CP932)", "Korean (CP949)", "Windows-1252", "Windows-1251" };
        Set(initial);
        LegacyEncoding.SelectionChanged += (_,_) => UseRules.IsChecked = true;
        foreach (var check in new[]{LineEndings,TrimTail,AllWhitespace,EmptyLines,IgnoreCase,Encoding})
            check.IsCheckedChanged += (_,_) => UseRules.IsChecked = true;
        Expressions.TextChanged += (_,_) =>
        {
            if (Expressions.IsFocused) UseRules.IsChecked = true;
        };
    }
    private void Set(CompareOptions options)
    {
        var ignore = options.Ignore;
        IgnoreAdded.IsChecked=ignore.IgnoreAdded;
        IgnoreDeleted.IsChecked=ignore.IgnoreDeleted;
        IgnoreModified.IsChecked=ignore.IgnoreModified;
        IgnoreProperties.IsChecked=ignore.IgnoreProperties;
        Files.Text=ignore.Files;
        Folders.Text=ignore.Directories;
        Suffixes.Text=ignore.Extensions;
        MatchCase.IsChecked=ignore.CaseSensitive;
        var rules=options.Rules;
        LineEndings.IsChecked=rules.IgnoreLineEndings;
        TrimTail.IsChecked=rules.TrimTrailingSpace;
        AllWhitespace.IsChecked=rules.IgnoreWhitespace;
        EmptyLines.IsChecked=rules.IgnoreEmptyLines;
        IgnoreCase.IsChecked=rules.IgnoreCase;
        Encoding.IsChecked=rules.IgnoreEncoding;
        Expressions.Text=rules.ExcludeExpressions;
        LegacyEncoding.SelectedIndex=Math.Max(0,Array.IndexOf(EncodingIds,rules.LegacyCodePage));
        UseRules.IsChecked=options.Mode==ComparisonMode.Rules;
    }
    private void SaveClick(object? sender,RoutedEventArgs e)
    {
        static string Read(TextBox box) => string.Join("\n",IgnoreOptions.Patterns(box.Text));
        var ignore = new IgnoreOptions(Read(Files),Read(Folders),Read(Suffixes),MatchCase.IsChecked==true,
            IgnoreAdded:IgnoreAdded.IsChecked==true, IgnoreDeleted:IgnoreDeleted.IsChecked==true,
            IgnoreModified:IgnoreModified.IsChecked==true, IgnoreProperties:IgnoreProperties.IsChecked==true);
        var rules = new RuleOptions(LineEndings.IsChecked==true, TrimTail.IsChecked==true, AllWhitespace.IsChecked==true,
            EmptyLines.IsChecked==true, IgnoreCase.IsChecked==true, Encoding.IsChecked==true, Read(Expressions),
            EncodingIds[Math.Max(0,LegacyEncoding.SelectedIndex)]);
        try
        {
            _ = new IgnoreMatcher(ignore);
            _ = new TextRules(rules);
            var mode = UseRules.IsChecked==true ? ComparisonMode.Rules :
                _initial.Mode == ComparisonMode.Rules ? ComparisonMode.Binary : _initial.Mode;
            Close(new CompareOptions(mode,ignore,rules));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            Hint.Text=ex.Message;
            Hint.Foreground=Palette.Red;
        }
    }
    private void ResetClick(object? sender,RoutedEventArgs e) => Set(CompareOptions.Default);
    private void CancelClick(object? sender,RoutedEventArgs e) => Close();
}
