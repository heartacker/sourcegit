using System;
using System.Threading.Tasks;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input.Platform;
using Avalonia.Media;

namespace SourceGit.Views
{
    public static class ControlExtensions
    {
        public static Control CreateFromViewModels(object data)
        {
            if (data != null)
            {
                // 1. Compiled factory table. NativeAOT cannot resolve types by name
                //    (Assembly.GetType(string) returns null even for fully rooted
                //    assemblies), so this must be the primary resolution path.
                var control = ViewFactory.Create(data);
                if (control != null)
                    return control;

                // 2. Reflection fallback. Works on CoreCLR; under NativeAOT the lookup
                //    below always fails, which is why the table above must stay complete.
                var dataTypeName = data.GetType().FullName;
                if (!string.IsNullOrEmpty(dataTypeName) && dataTypeName.Contains(".ViewModels.", StringComparison.Ordinal))
                {
                    var viewTypeName = dataTypeName.Replace(".ViewModels.", ".Views.");
                    var viewType = typeof(ControlExtensions).Assembly.GetType(viewTypeName);
                    if (viewType != null)
                        return Activator.CreateInstance(viewType) as Control;
                }
            }

            // 3. Never return null or throw: callers run this inside the Avalonia layout
            //    pass, where an unhandled exception fail-fasts NativeAOT apps.
            return new TextBlock()
            {
                Text = "Cannot resolve view for " + (data?.GetType().FullName ?? "<null>"),
                Margin = new Thickness(16),
                TextWrapping = TextWrapping.Wrap,
            };
        }

        public static async Task CopyTextAsync(this Control control, string text)
        {
            var topLevel = TopLevel.GetTopLevel(control) as Window;
            if (topLevel == null)
                return;

            try
            {
                if (topLevel.Clipboard is { } clipboard)
                    await clipboard.SetTextAsync(text);
            }
            catch (Exception e)
            {
                await new Alert().ShowAsync(topLevel, "Failed to copy text to clipboard: " + e.Message, true);
            }
        }

        public static Path CreateMenuIcon(this Control control, string iconKey)
        {
            if (control?.FindResource(iconKey) is StreamGeometry geo)
            {
                return new Path()
                {
                    Data = geo,
                    Width = 12,
                    Height = 12,
                    Stretch = Stretch.Uniform
                };
            }

            return null;
        }

        public static void ShowWindow(this Control control, object data)
        {
            if (data == null)
                return;

            if (data is not ChromelessWindow window)
            {
                window = CreateFromViewModels(data) as ChromelessWindow;
                if (window == null)
                    return;

                window.DataContext = data;
            }

            do
            {
                var owner = TopLevel.GetTopLevel(control) as Window;
                if (owner != null)
                {
                    // Get the screen where current window locates.
                    var screen = owner.Screens.ScreenFromWindow(owner) ?? owner.Screens.Primary;
                    if (screen == null)
                        break;

                    // Calculate the startup position (Center Screen Mode) of target window
                    var rect = new PixelRect(PixelSize.FromSize(window.ClientSize, owner.DesktopScaling));
                    var centeredRect = screen.WorkingArea.CenterRect(rect);
                    if (owner.Screens.ScreenFromPoint(centeredRect.Position) == null)
                        break;

                    // Use the startup position
                    window.WindowStartupLocation = WindowStartupLocation.Manual;
                    window.Position = centeredRect.Position;
                }
            } while (false);

            window.Show();
        }

        public static Task ShowDialogAsync(this Control control, object data)
        {
            var owner = TopLevel.GetTopLevel(control) as Window;
            if (owner == null)
                return Task.CompletedTask;

            if (data is ChromelessWindow window)
                return window.ShowDialog(owner);

            window = CreateFromViewModels(data) as ChromelessWindow;
            if (window != null)
            {
                window.DataContext = data;
                return window.ShowDialog(owner);
            }

            // Returning null here would make "await ShowDialogAsync(...)" throw NRE.
            return Task.CompletedTask;
        }
    }
}
