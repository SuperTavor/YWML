using YWML.Android.Services;
using YWML.Src.ConfigManager;
using YWML.Src.ConfigManager.DataClasses;
using YWML.Src.Utils.GeneralUtils;

namespace YWML.Android.Pages
{
    public partial class SettingsPage : ContentPage
    {
        private readonly List<(CSettingsField Field, Func<object?> GetValue, Action<object?> SetValue)> _bindings = new();

        public SettingsPage()
        {
            InitializeComponent();

            VersionLabel.Text = $"YWML {CGeneralUtils.APP_VERSION}";
            BuildConfigFields();
        }

        protected override void OnAppearing()
        {
            base.OnAppearing();
            UpdateUserFolderLabel();
            RefreshConfigFields();
        }

        private void UpdateUserFolderLabel()
        {
            var path = CAppState.Current.UserFolder.DisplayPath;
            UserFolderLabel.Text = string.IsNullOrEmpty(path) ? "User folder: not set" : $"User folder: {path}";
        }

        private async void OnChooseFolder(object? sender, EventArgs e)
        {
            var uri = await CAndroidFolderPicker.PickAsync();
            if (uri != null)
            {
                CAppState.Current.UserFolder.Set(uri);
                UpdateUserFolderLabel();
            }
        }

        private void OnClearFolder(object? sender, EventArgs e)
        {
            CAppState.Current.UserFolder.Clear();
            UpdateUserFolderLabel();
        }

        private async void OnShowSetup(object? sender, EventArgs e)
        {
            await Navigation.PushModalAsync(new OnboardingPage());
        }

        private async void OnManageExtensions(object? sender, EventArgs e)
        {
            await Navigation.PushModalAsync(new ExtensionsPage());
        }

        private void BuildConfigFields()
        {
            Style? smallButtonStyle =
                Application.Current?.Resources.TryGetValue("SmallButton", out var styleObj) == true && styleObj is Style style
                    ? style
                    : null;

            Style? iconButtonStyle =
                Application.Current?.Resources.TryGetValue("IconButton", out var iconStyleObj) == true && iconStyleObj is Style iconStyle
                    ? iconStyle
                    : null;

            string? currentSection = null;

            foreach (var field in CConfigManager.GetSettingsFields())
            {
                var attr = field.Attribute;

                if (!string.IsNullOrWhiteSpace(attr.Section) && attr.Section != currentSection)
                {
                    currentSection = attr.Section;
                    ConfigFieldsLayout.Children.Add(new Label
                    {
                        Text = currentSection,
                        FontAttributes = FontAttributes.Bold,
                        FontSize = 16,
                        Margin = new Thickness(0, 8, 0, 0),
                    });
                }

                switch (attr.Control)
                {
                    case SSettingControl.TextBox:
                        AddTextBox(field, smallButtonStyle);
                        break;

                    case SSettingControl.NumericUpDown:
                        AddNumericUpDown(field);
                        break;

                    case SSettingControl.CheckBox:
                        AddCheckBox(field);
                        break;

                    case SSettingControl.StringList:
                        AddStringList(field, smallButtonStyle, iconButtonStyle);
                        break;
                }
            }

            RefreshConfigFields();
        }

        private void AddTextBox(CSettingsField field, Style? smallButtonStyle)
        {
            var attr = field.Attribute;

            ConfigFieldsLayout.Children.Add(new Label
            {
                Text = attr.DisplayName,
                FontAttributes = FontAttributes.Bold,
            });

            var entry = new Entry
            {
                Placeholder = attr.DisplayName,
            };

            if (attr.Resettable)
            {
                var reset = new Button
                {
                    Text = "Reset",
                    Style = smallButtonStyle,
                    VerticalOptions = LayoutOptions.Center,
                };
                reset.Clicked += (_, _) => entry.Text = field.GetDefaultValue() as string ?? string.Empty;

                var row = new Grid
                {
                    ColumnDefinitions =
                    {
                        new ColumnDefinition(GridLength.Star),
                        new ColumnDefinition(GridLength.Auto),
                    },
                    ColumnSpacing = 8,
                };
                row.Add(entry, 0);
                row.Add(reset, 1);

                ConfigFieldsLayout.Children.Add(row);
            }
            else
            {
                ConfigFieldsLayout.Children.Add(entry);
            }

            AddDescription(attr.Description);

            _bindings.Add((field, () => entry.Text, value => entry.Text = value as string ?? string.Empty));
        }

        private void AddNumericUpDown(CSettingsField field)
        {
            var attr = field.Attribute;

            ConfigFieldsLayout.Children.Add(new Label
            {
                Text = attr.DisplayName,
                FontAttributes = FontAttributes.Bold,
            });

            var entry = new Entry
            {
                Placeholder = attr.DisplayName,
                Keyboard = Keyboard.Numeric,
            };

            ConfigFieldsLayout.Children.Add(entry);
            AddDescription(attr.Description);

            _bindings.Add((field, () => entry.Text, value => entry.Text = value is int num ? num.ToString() : string.Empty));
        }

        private void AddCheckBox(CSettingsField field)
        {
            var attr = field.Attribute;

            var toggle = new Switch
            {
                VerticalOptions = LayoutOptions.Center,
                HorizontalOptions = LayoutOptions.End,
            };

            var row = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition(GridLength.Star),
                    new ColumnDefinition(GridLength.Auto),
                },
                ColumnSpacing = 8,
            };
            row.Add(new Label
            {
                Text = attr.DisplayName,
                FontAttributes = FontAttributes.Bold,
                VerticalOptions = LayoutOptions.Center,
            }, 0);
            row.Add(toggle, 1);

            ConfigFieldsLayout.Children.Add(row);
            AddDescription(attr.Description);

            _bindings.Add((field, () => toggle.IsToggled, value => toggle.IsToggled = value is bool flag && flag));
        }

        private void AddStringList(CSettingsField field, Style? smallButtonStyle, Style? iconButtonStyle)
        {
            var attr = field.Attribute;

            ConfigFieldsLayout.Children.Add(new Label
            {
                Text = attr.DisplayName,
                FontAttributes = FontAttributes.Bold,
            });

            var rowsLayout = new VerticalStackLayout { Spacing = 8 };
            var entries = new List<Entry>();

            void AddRow(string text, bool focus = false)
            {
                var entry = new Entry
                {
                    Text = text,
                    Placeholder = attr.DisplayName,
                };

                var removeBtn = new Button
                {
                    Text = "✕",
                    Style = iconButtonStyle,
                    VerticalOptions = LayoutOptions.Center,
                };

                var row = new Grid
                {
                    ColumnDefinitions =
                    {
                        new ColumnDefinition(GridLength.Star),
                        new ColumnDefinition(GridLength.Auto),
                    },
                    ColumnSpacing = 8,
                };
                row.Add(entry, 0);
                row.Add(removeBtn, 1);

                removeBtn.Clicked += (_, _) =>
                {
                    entries.Remove(entry);
                    rowsLayout.Children.Remove(row);
                };

                entries.Add(entry);
                rowsLayout.Children.Add(row);

                if (focus)
                {
                    entry.Focus();
                }
            }

            void Populate(IEnumerable<string>? values)
            {
                entries.Clear();
                rowsLayout.Children.Clear();

                var items = values?.ToList() ?? new List<string>();
                if (items.Count == 0)
                {
                    items.Add(string.Empty);
                }

                foreach (var item in items)
                {
                    AddRow(item);
                }
            }

            ConfigFieldsLayout.Children.Add(rowsLayout);

            var actions = new HorizontalStackLayout { Spacing = 8 };

            var add = new Button
            {
                Text = "+ Add",
                Style = smallButtonStyle,
            };
            add.Clicked += (_, _) => AddRow(string.Empty, focus: true);
            actions.Children.Add(add);

            if (attr.Resettable)
            {
                var reset = new Button
                {
                    Text = "Reset",
                    Style = smallButtonStyle,
                };
                reset.Clicked += (_, _) => Populate(field.GetDefaultValue() as IEnumerable<string>);
                actions.Children.Add(reset);
            }

            ConfigFieldsLayout.Children.Add(actions);
            AddDescription(attr.Description);

            _bindings.Add((
                field,
                () => entries.Select(entry => entry.Text ?? string.Empty).ToList(),
                value => Populate(value as IEnumerable<string>)));
        }

        private void AddDescription(string? description)
        {
            if (string.IsNullOrWhiteSpace(description))
            {
                return;
            }

            ConfigFieldsLayout.Children.Add(new Label
            {
                Text = description,
                FontSize = 12,
                TextColor = Colors.Gray,
            });
        }

        private void RefreshConfigFields()
        {
            foreach (var (field, _, setValue) in _bindings)
            {
                setValue(field.GetValue(CConfigManager.Cfg));
            }
        }

        private async void OnSaveSettings(object? sender, EventArgs e)
        {
            var updated = CConfigManager.Cfg;

            foreach (var (field, getValue, _) in _bindings)
            {
                if (!field.TryValidate(getValue(), out var normalized, out var error))
                {
                    await DisplayAlert("YWML", error ?? "Invalid setting value.", "OK");
                    return;
                }

                updated = field.WithValue(updated, normalized);
            }

            CConfigManager.Cfg = updated;
            CConfigManager.UpdateConfig();
            CAppState.Current.RemoteCatalogRefreshed = false;
            RefreshConfigFields();
            await DisplayAlert("YWML", "Saved.", "OK");
        }
    }
}
