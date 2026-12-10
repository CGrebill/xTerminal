using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Themes.Fluent;

[assembly: AvaloniaTestApplication(typeof(S08.Avalonia.TestApp))]

namespace S08.Avalonia;

public sealed class TestApp : Application
{
    public override void Initialize() => Styles.Add(new FluentTheme());

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<TestApp>().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).UseSkia();
}

public sealed class HeadlessSmokeTests
{
    [AvaloniaFact]
    public void Window_with_text_box_accepts_typing_and_renders()
    {
        var input = new TextBox { Width = 300 };
        var window = new Window { Content = input, Width = 400, Height = 100 };
        window.Show();
        input.Focus();

        window.KeyTextInput("Navigate src");
        var frame = window.CaptureRenderedFrame();

        Assert.Equal("Navigate src", input.Text);
        Assert.NotNull(frame);
        Assert.True(frame!.PixelSize.Width > 0);
    }
}
