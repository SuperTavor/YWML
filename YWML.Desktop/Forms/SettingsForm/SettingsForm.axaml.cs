using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using YWML.Src.ConfigManager;
using YWML.Src.ConfigManager.DataClasses;
using YWML.Src.Utils.GeneralUtils;

namespace YWML.Src.Forms
{
    public partial class SettingsForm : Window
    {
        private readonly List<(CSettingsField Field, Func<object?> GetValue)> _bindings = new();

        public SettingsForm()
        {
            InitializeComponent();
            BuildFields();
        }

        private void BuildFields()
        {
            var brandFont = ResolveFont("BrandFont");
            var pathFont = ResolveFont("PathFont");

            string? currentSection = null;
            foreach (var field in CConfigManager.GetSettingsFields())
            {
                var attribute = field.Attribute;
                if (!string.IsNullOrWhiteSpace(attribute.Section) && attribute.Section != currentSection)
                {
                    currentSection = attribute.Section;
                    fieldsPanel.Children.Add(new TextBlock
                    {
                        Text = currentSection,
                        FontFamily = brandFont,
                        FontSize = 14,
                        FontWeight = FontWeight.SemiBold,
                        Margin = new Thickness(0, 6, 0, 0),
                    });
                }

                object? currentValue = field.GetValue(CConfigManager.Cfg);

                var (container, getValue) = attribute.Control switch
                {
                    SSettingControl.NumericUpDown => BuildNumeric(field, currentValue, pathFont),
                    SSettingControl.CheckBox => BuildCheckBox(field, currentValue),
                    SSettingControl.StringList => BuildStringList(field, currentValue, pathFont),
                    _ => BuildTextBox(field, currentValue, pathFont),
                };

                fieldsPanel.Children.Add(container);
                _bindings.Add((field, getValue));
            }
        }

        private FontFamily ResolveFont(string key)
        {
            return this.TryFindResource(key, out var value) && value is FontFamily font ? font : FontFamily.Default;
        }

        private static (Control Container, Func<object?> GetValue) BuildTextBox(CSettingsField field, object? currentValue, FontFamily pathFont)
        {
            var attribute = field.Attribute;
            var container = new StackPanel { Spacing = 4 };
            container.Children.Add(BuildLabel(attribute.DisplayName));

            var textBox = new TextBox
            {
                Text = currentValue as string ?? string.Empty,
                FontFamily = pathFont,
                FontSize = 13,
            };

            if (attribute.Resettable)
            {
                var resetBtn = new Button
                {
                    Content = "Reset",
                    Height = 32,
                    Padding = new Thickness(10, 0),
                };
                resetBtn.Click += (_, _) => textBox.Text = field.GetDefaultValue() as string ?? string.Empty;

                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,8,Auto") };
                row.Children.Add(textBox);
                Grid.SetColumn(resetBtn, 2);
                row.Children.Add(resetBtn);
                container.Children.Add(row);
            }
            else
            {
                container.Children.Add(textBox);
            }

            AddDescription(container, attribute.Description);
            return (container, () => textBox.Text);
        }

        private static (Control Container, Func<object?> GetValue) BuildStringList(CSettingsField field, object? currentValue, FontFamily pathFont)
        {
            var attribute = field.Attribute;
            var container = new StackPanel { Spacing = 6 };
            container.Children.Add(BuildLabel(attribute.DisplayName));

            var rowsPanel = new StackPanel { Spacing = 6 };
            var textBoxes = new List<TextBox>();

            void AddRow(string text, bool focus = false)
            {
                var textBox = new TextBox
                {
                    Text = text,
                    FontFamily = pathFont,
                    FontSize = 13,
                };

                var removeBtn = new Button
                {
                    Content = "✕",
                    Width = 32,
                    Height = 32,
                    Padding = new Thickness(0),
                };

                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,8,Auto") };
                row.Children.Add(textBox);
                Grid.SetColumn(removeBtn, 2);
                row.Children.Add(removeBtn);

                removeBtn.Click += (_, _) =>
                {
                    textBoxes.Remove(textBox);
                    rowsPanel.Children.Remove(row);
                };

                textBoxes.Add(textBox);
                rowsPanel.Children.Add(row);

                if (focus)
                {
                    textBox.Focus();
                }
            }

            void Populate(IEnumerable<string>? values)
            {
                textBoxes.Clear();
                rowsPanel.Children.Clear();

                var any = false;
                foreach (var value in values ?? Enumerable.Empty<string>())
                {
                    any = true;
                    AddRow(value);
                }

                if (!any)
                {
                    AddRow(string.Empty);
                }
            }

            Populate(currentValue as IEnumerable<string>);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };

            var addBtn = new Button
            {
                Content = "+ Add",
                Height = 30,
                Padding = new Thickness(10, 0),
            };
            addBtn.Click += (_, _) => AddRow(string.Empty, focus: true);
            actions.Children.Add(addBtn);

            if (attribute.Resettable)
            {
                var resetBtn = new Button
                {
                    Content = "Reset",
                    Height = 30,
                    Padding = new Thickness(10, 0),
                };
                resetBtn.Click += (_, _) => Populate(field.GetDefaultValue() as IEnumerable<string>);
                actions.Children.Add(resetBtn);
            }

            container.Children.Add(rowsPanel);
            container.Children.Add(actions);
            AddDescription(container, attribute.Description);
            return (container, () => textBoxes.Select(tb => tb.Text ?? string.Empty).ToList());
        }

        private static (Control Container, Func<object?> GetValue) BuildNumeric(CSettingsField field, object? currentValue, FontFamily pathFont)
        {
            var attribute = field.Attribute;
            var container = new StackPanel { Spacing = 4 };
            container.Children.Add(BuildLabel(attribute.DisplayName));

            var numeric = new NumericUpDown
            {
                Width = 110,
                HorizontalAlignment = HorizontalAlignment.Left,
                Increment = 1,
                FormatString = "0",
                ShowButtonSpinner = false,
                FontFamily = pathFont,
                FontSize = 13,
            };

            if (attribute.Min < attribute.Max)
            {
                numeric.Minimum = attribute.Min;
                numeric.Maximum = attribute.Max;
            }

            numeric.Value = Convert.ToDecimal(currentValue ?? 0);

            container.Children.Add(numeric);
            AddDescription(container, attribute.Description);
            return (container, () => numeric.Text is not null ? (object)numeric.Text : numeric.Value);
        }

        private static (Control Container, Func<object?> GetValue) BuildCheckBox(CSettingsField field, object? currentValue)
        {
            var attribute = field.Attribute;
            var container = new StackPanel { Spacing = 4 };

            var checkBox = new CheckBox
            {
                Content = attribute.DisplayName,
                IsChecked = currentValue is bool flag && flag,
                FontWeight = FontWeight.SemiBold,
            };

            container.Children.Add(checkBox);
            AddDescription(container, attribute.Description);
            return (container, () => checkBox.IsChecked == true);
        }

        private static TextBlock BuildLabel(string text)
        {
            var label = new TextBlock { Text = text };
            label.Classes.Add("body");
            return label;
        }

        private static void AddDescription(StackPanel container, string? description)
        {
            if (string.IsNullOrWhiteSpace(description))
            {
                return;
            }

            var hint = new TextBlock
            {
                Text = description,
                TextWrapping = TextWrapping.Wrap,
            };
            hint.Classes.Add("hint");
            container.Children.Add(hint);
        }

        private async void saveBtn_Click(object? sender, RoutedEventArgs e)
        {
            var updated = CConfigManager.Cfg;

            foreach (var (field, getValue) in _bindings)
            {
                if (!field.TryValidate(getValue(), out var normalized, out var error))
                {
                    await CUiUtils.ShowMessageAsync(this, error ?? "Invalid setting value.");
                    return;
                }

                updated = field.WithValue(updated, normalized);
            }

            CConfigManager.Cfg = updated;
            CConfigManager.UpdateConfig();
            Close(true);
        }

        private void cancelBtn_Click(object? sender, RoutedEventArgs e)
        {
            Close(false);
        }

        private async void manageExtensionsBtn_Click(object? sender, RoutedEventArgs e)
        {
            await new ExtensionLibraryForm().ShowDialog(this);
        }

        private async void locateConfigBtn_Click(object? sender, RoutedEventArgs e)
        {
            var filePath = Path.GetFullPath(CGeneralUtils.WritableConfigPath);
            if (File.Exists(filePath))
            {
                ProcessStartInfo psi;
                if (OperatingSystem.IsWindows())
                {
                    psi = new ProcessStartInfo
                    {
                        FileName = "explorer.exe",
                        Arguments = $"/select,\"{filePath}\"",
                        UseShellExecute = true
                    };
                }
                else if (OperatingSystem.IsMacOS())
                {
                    psi = new ProcessStartInfo
                    {
                        FileName = "open",
                        UseShellExecute = false
                    };
                    psi.ArgumentList.Add("-R");
                    psi.ArgumentList.Add(filePath);
                }
                else
                {
                    psi = new ProcessStartInfo
                    {
                        FileName = "xdg-open",
                        UseShellExecute = false
                    };
                    psi.ArgumentList.Add(Path.GetDirectoryName(filePath)!);
                }

                Process.Start(psi);
            }
            else
            {
                await CUiUtils.ShowMessageAsync(this, "Config file is not found.");
            }
        }
    }
}
