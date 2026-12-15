using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using XTerminal.Core.Content;
using XTerminal.Extensibility;

namespace XTerminal.UI.Views;

/// <summary>The image view (R-013, §6.2) of one <see cref="ImageResult"/>. It reads the header from the bytes itself, since
/// views trust no item: over <see cref="ImageLimits"/> it says so and decodes nothing; otherwise it decodes on a worker, at
/// most as wide as the window, and shows the first frame.</summary>
public sealed class ImageView : UserControl
{
    private readonly Image _image;
    private readonly TextBlock _text;
    private Bitmap? _bitmap;
    private ImageResult? _pending;
    private ImageInfo? _info;
    private int _generation;

    /// <summary>Creates the view; its data context is an <see cref="ImageResult"/>.</summary>
    public ImageView()
    {
        _image = new Image
        {
            Stretch = Stretch.Uniform,
            StretchDirection = StretchDirection.DownOnly,
            HorizontalAlignment = HorizontalAlignment.Left,
            MaxHeight = 480,
        };
        _text = new TextBlock { TextWrapping = TextWrapping.Wrap, IsVisible = false };
        _text.Classes.Add("muted");
        Content = new StackPanel { Spacing = 2, Children = { _image, _text } };
        HorizontalAlignment = HorizontalAlignment.Left;
    }

    /// <summary>The image control.</summary>
    public Image Image => _image;

    /// <summary>What the view says instead of the image (too large, not decodable), or empty.</summary>
    public string Message => _text.IsVisible ? _text.Text ?? string.Empty : string.Empty;

    /// <summary>The decoding in progress or done: its bitmap, or null when nothing was decoded.</summary>
    public Task<Bitmap?> Decoded { get; private set; } = Task.FromResult<Bitmap?>(null);

    /// <summary>True once a decode was started for the current item.</summary>
    public bool DecodeStarted { get; private set; }

    /// <inheritdoc/>
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _generation++;
        _pending = null;
        _info = null;
        DecodeStarted = false;
        Decoded = Task.FromResult<Bitmap?>(null);
        _image.Source = null;
        _bitmap?.Dispose();
        _bitmap = null;
        Say(null);
        if (DataContext is not ImageResult result)
        {
            return;
        }

        AutomationProperties.SetName(this, result.ToText());
        if (!ImageHeader.TryRead(result.Bytes.Span, result.Bytes.Length, out ImageInfo info))
        {
            Say("This image can't be shown: its header isn't one xTerminal reads.");
            return;
        }

        if (!ImageLimits.Fits(info.Width, info.Height, result.Bytes.Length))
        {
            Say(string.Create(CultureInfo.InvariantCulture, $"Too large to show ({info.Width} × {info.Height})"));
            return;
        }

        _info = info;
        _pending = result;
        if (this.IsAttachedToVisualTree())
        {
            StartDecode();
        }
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        StartDecode();
    }

    private void StartDecode()
    {
        if (_pending is not { } result || _info is not { } info)
        {
            return;
        }

        _pending = null;
        TopLevel? top = TopLevel.GetTopLevel(this);
        double scale = top?.RenderScaling ?? 1;
        double width = top is { ClientSize.Width: > 0 } ? top.ClientSize.Width : info.Width;
        int target = Math.Clamp((int)Math.Ceiling(width * scale), 1, info.Width);
        int generation = _generation;
        ReadOnlyMemory<byte> bytes = result.Bytes;
        DecodeStarted = true;
        Decoded = Task.Run(() => Decode(bytes, target));
        _ = Decoded.ContinueWith(
            done => Dispatcher.UIThread.Post(() => Show(done, generation)),
            CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    private static Bitmap? Decode(ReadOnlyMemory<byte> bytes, int width)
    {
        using Stream stream = MemoryMarshal.TryGetArray(bytes, out ArraySegment<byte> segment) && segment.Array is not null
            ? new MemoryStream(segment.Array, segment.Offset, segment.Count, writable: false)
            : new MemoryStream(bytes.ToArray(), writable: false);
        return Bitmap.DecodeToWidth(stream, width, BitmapInterpolationMode.HighQuality);
    }

    private void Show(Task<Bitmap?> done, int generation)
    {
        if (generation != _generation)
        {
            if (done.IsCompletedSuccessfully)
            {
                done.Result?.Dispose();
            }

            return;
        }

        if (!done.IsCompletedSuccessfully || done.Result is not { } bitmap)
        {
            _ = done.Exception;
            Say("This image can't be decoded.");
            return;
        }

        _bitmap = bitmap;
        _image.Source = bitmap;
    }

    private void Say(string? text)
    {
        _text.Text = text ?? string.Empty;
        _text.IsVisible = text is not null;
    }
}
