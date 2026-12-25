using KeySense.Core;
using Xunit;

public sealed class LanguageTests : IDisposable
{
    readonly string root = Path.Combine(Path.GetTempPath(), "ks-lang-" + Guid.NewGuid().ToString("N"));

    void Pack(string name, string json)
    {
        var folder = Directory.CreateDirectory(Path.Combine(root, "Config", "Languages"));
        File.WriteAllText(Path.Combine(folder.FullName, name + ".json"), json);
    }

    [Fact]
    public void BuiltInLanguagesAreCompleteAndChangingLanguagePersists()
    {
        var catalog = new LanguageCatalog(root);
        Assert.Equal("zh-CN",catalog.Active.Code);
        var original = catalog.Active.Strings;
        foreach (var language in catalog.Choices)
        {
            Assert.Equal(original.Keys.Order(),language.Strings.Keys.Order());
            foreach (var (key,value) in language.Strings)
                Assert.True(LanguageCatalog.MatchesTemplate(original[key],value), key);
        }
        Assert.True(catalog.Select("en-US"));
        Assert.Equal("en-US",new LanguageCatalog(root).Active.Code);
        Assert.Contains("Shift",catalog.Text("finger.shift","Left little","Right ring","L"));
        Assert.Contains("Right ring",catalog.Text("finger.shift","Left little","Right ring","L"));
        Assert.Equal("Progressive",catalog.Text("nav.progressive"));
        Assert.False(catalog.Select("unavailable"));
        Assert.Equal("en-US",catalog.Active.Code);
        Assert.True(catalog.Select("zh-CN",persist:false));
        Assert.Equal("渐进训练",catalog.Text("nav.progressive"));
        Assert.Equal("en-US",new LanguageCatalog(root).Active.Code);
    }

    [Fact]
    public void AThirdLanguageCanReorderPlaceholdersAndFallBackPerEntry()
    {
        Pack("demo","""
          {"code":"fr-FR","name":"Français","strings":{
            "nav.progressive":"Progression","finger.shift":"{2} / {1} / {0}",
            "finger.key":"{0} {9}","nav.english":"  ","nav.drills":"{0:X999999999}"
          }}
          """);
        var catalog = new LanguageCatalog(root);
        Assert.True(catalog.Select("fr-FR"));
        Assert.Equal("Progression",catalog.Text("nav.progressive"));
        Assert.Equal("L / B / A",catalog.Text("finger.shift","A","B","L"));
        Assert.Equal("A  ·  B",catalog.Text("finger.key","A","B"));
        Assert.Equal("英文逐轮",catalog.Text("nav.english"));
        Assert.Equal("标准指法",catalog.Text("nav.drills"));
        Assert.Equal("全键训练",catalog.Text("nav.all"));
        Assert.Equal("fr-FR",new LanguageCatalog(root).Active.Code);
        File.Delete(Path.Combine(root,"Config","Languages","demo.json"));
        Assert.Equal("zh-CN",new LanguageCatalog(root).Active.Code);
    }

    [Fact]
    public void ASetupDefaultDoesNotReplaceAnExplicitLanguageChoice()
    {
        var path = Directory.CreateDirectory(Path.Combine(root,"install")).FullName;
        File.WriteAllText(Path.Combine(path,"KeySense.install.ini"),"[Install]\nLanguage=en-US\nData=Data");
        var catalog = new LanguageCatalog(root, path);
        Assert.Equal("en-US",catalog.Active.Code);
        Assert.True(catalog.Select("zh-CN"));
        Assert.Equal("zh-CN",new LanguageCatalog(root,path).Active.Code);
    }

    [Fact]
    public void AnUnwritablePreferenceStillAllowsAnInMemorySwitch()
    {
        Directory.CreateDirectory(Path.Combine(root,"Config","language.txt"));
        var catalog = new LanguageCatalog(root);
        Assert.False(catalog.Select("en-US"));
        Assert.Equal("All keys",catalog.Text("nav.all"));
    }

    [Fact]
    public void AFailedPackDoesNotHideOtherLanguagesOrExecuteFormattingInstructions()
    {
        Pack("a-broken","""{"name":"Corrupt","strings":{"nav.all":false}}""");
        Pack("b-valid","""
          {"code":"es","name":"Español","strings":{
            "nav.all":"Todas","finger.shift":"{0} {1} {2,1000000}",
            "welcome.level":"{0} {0} {1} {2}","finger.key":"{0}{1}{"
          }}
          """);
        var catalog = new LanguageCatalog(root);
        Assert.True(catalog.Select("es"));
        Assert.Equal("Todas",catalog.Text("nav.all"));
        Assert.Equal("A按住 Shift  +  B按 L",catalog.Text("finger.shift","A","B","L"));
        Assert.Equal("A  ·  B",catalog.Text("finger.key","A","B"));
        Assert.Equal("L  ·  已开放 6 键   ENIARL",catalog.Text("welcome.level","L",6,"ENIARL"));
    }

    [Fact]
    public void BrokenPacksCannotDisableOrOverrideTheBuiltInChoices()
    {
        Pack("broken","{");
        Pack("invalid","""{"code":"../xx","name":"X","strings":{}}""");
        Pack("override","""{"code":"EN-us","name":"Override","strings":{"nav.all":"X"}}""");
        Pack("empty","""{"code":"de-DE","name":"Deutsch","strings":null}""");
        var catalog = new LanguageCatalog(root);
        Assert.True(catalog.HasInvalidTranslations);
        Assert.DoesNotContain(catalog.Choices,p => p.Code == "../xx" || p.Name == "Override");
        Assert.Single(catalog.Choices,p => p.Code.Equals("en-US",StringComparison.OrdinalIgnoreCase));
        Assert.True(catalog.Select("en-US",persist:false));
        Assert.Equal("All keys",catalog.Text("nav.all"));
    }

    public void Dispose()
    {
        if (Directory.Exists(root)) Directory.Delete(root,true);
    }
}
