using KeySense.Core;
using static KeySense.Core.I18n;

namespace KeySense.App;

public partial class MainWindow
{
    void InitializeLanguagePicker()
    {
        LanguagePicker.ItemsSource = Catalog.Choices;
        LanguagePicker.SelectedValue = Catalog.Active.Code;
        ApplyLanguage();
        LanguagePicker.SelectionChanged += (_, _) =>
        {
            if (LanguagePicker.SelectedItem is not LanguagePack pack || pack == Catalog.Active) return;
            bool saved = Catalog.Select(pack.Code);
            ApplyLanguage();
            // Refresh the same lesson. Do not dispatch a mode change or settle the current word.
            renderedBaseline = null;
            reviewTheme = null;
            model.Refresh();
            if (Overlay.IsVisible)
            {
                if (AnalysisPage.IsVisible) LoadAnalysis(preserveView: true);
                else RenderHistoryRows();
            }
            if (!saved) Notice.Text = T("language.unsaved");
        };
    }

    void ApplyLanguage()
    {
        foreach (var key in Catalog.Keys)
            Resources["Lang." + key] = T(key);

        ThemeToggle.Content = lightTheme ? T("theme.dark") : T("theme.light");
        VersionLabel.Text = T("footer.version", typeof(App).Assembly.GetName().Version?.ToString(3));
        DataDirLabel.Text = T("data.path", Trainer.DirectoryPath);
        if (model.State.Live?.Course is not { } initial) return;
        int selected = Math.Max(0, StartLevel.SelectedIndex);
        StartLevel.Items.Clear();
        for (int n = 6; n <= initial.Order.Length; n++)
            StartLevel.Items.Add(T("welcome.level", char.ToUpperInvariant(initial.Order[n - 1]),
                n, initial.Order[..n].ToUpperInvariant()));
        StartLevel.SelectedIndex = selected;
    }
}
