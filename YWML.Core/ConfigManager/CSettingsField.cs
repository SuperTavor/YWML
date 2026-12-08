using System.Globalization;
using System.Reflection;
using YWML.Src.ConfigManager.DataClasses;

namespace YWML.Src.ConfigManager
{
    public sealed class CSettingsField
    {
        public CSettingsField(PropertyInfo property, SettingsWindowAttribute attribute)
        {
            Property = property;
            Attribute = attribute;
        }

        public PropertyInfo Property { get; }
        public SettingsWindowAttribute Attribute { get; }

        public string Key => Property.Name;

        public object? GetValue(SConfigStructure config)
        {
            return Property.GetValue(config);
        }

        public SConfigStructure WithValue(SConfigStructure config, object? value)
        {
            object boxed = config;
            Property.SetValue(boxed, value);
            return (SConfigStructure)boxed;
        }

        public object? GetDefaultValue()
        {
            var value = Property.GetValue(CConfigManager.GetDefaultConfig());
            return value is List<string> list ? new List<string>(list) : value;
        }

        public bool TryValidate(object? value, out object? normalizedValue, out string? errorMessage)
        {
            normalizedValue = null;
            errorMessage = null;

            switch (Attribute.Control)
            {
                case SSettingControl.TextBox:
                    return TryValidateText(value, out normalizedValue, out errorMessage);

                case SSettingControl.NumericUpDown:
                    return TryValidateNumber(value, out normalizedValue, out errorMessage);

                case SSettingControl.CheckBox:
                    return TryValidateCheckBox(value, out normalizedValue, out errorMessage);

                case SSettingControl.StringList:
                    return TryValidateStringList(value, out normalizedValue, out errorMessage);

                default:
                    errorMessage = $"{Attribute.DisplayName} has an unsupported control type.";
                    return false;
            }
        }

        private bool TryValidateText(object? value, out object? normalizedValue, out string? errorMessage)
        {
            normalizedValue = null;
            errorMessage = null;

            string text = (value as string ?? value?.ToString() ?? string.Empty).Trim();

            if (!Attribute.AllowEmpty && string.IsNullOrEmpty(text))
            {
                errorMessage = $"{Attribute.DisplayName} cannot be empty.";
                return false;
            }

            if (Attribute.IsUrl && !string.IsNullOrEmpty(text)
                && !(Uri.TryCreate(text, UriKind.Absolute, out var uri)
                    && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)))
            {
                errorMessage = $"{Attribute.DisplayName} must be a valid HTTP or HTTPS URL.";
                return false;
            }

            normalizedValue = text;
            return true;
        }

        private bool TryValidateStringList(object? value, out object? normalizedValue, out string? errorMessage)
        {
            normalizedValue = null;
            errorMessage = null;

            if (value != null && value is not IEnumerable<string>)
            {
                errorMessage = $"{Attribute.DisplayName} must be a list of values.";
                return false;
            }

            var items = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var entry in (IEnumerable<string>?)value ?? Enumerable.Empty<string>())
            {
                var item = entry?.Trim();
                if (string.IsNullOrEmpty(item) || !seen.Add(item))
                {
                    continue;
                }

                items.Add(item);
            }

            if (!Attribute.AllowEmpty && items.Count == 0)
            {
                errorMessage = $"{Attribute.DisplayName} must contain at least one entry.";
                return false;
            }

            if (Attribute.IsUrl)
            {
                foreach (var item in items)
                {
                    if (!(Uri.TryCreate(item, UriKind.Absolute, out var uri)
                        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)))
                    {
                        errorMessage = $"\"{item}\" is not a valid HTTP or HTTPS URL.";
                        return false;
                    }
                }
            }

            normalizedValue = items;
            return true;
        }

        private bool TryValidateNumber(object? value, out object? normalizedValue, out string? errorMessage)
        {
            normalizedValue = null;
            errorMessage = null;

            int parsed;

            switch (value)
            {
                case int number:
                    parsed = number;
                    break;

                case decimal decimalNumber when decimal.Truncate(decimalNumber) == decimalNumber
                    && decimalNumber >= int.MinValue
                    && decimalNumber <= int.MaxValue:
                    parsed = (int)decimalNumber;
                    break;

                case string text when int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedText):
                    parsed = parsedText;
                    break;

                default:
                    errorMessage = $"{Attribute.DisplayName} must be a whole number.";
                    return false;
            }

            if (Attribute.Min < Attribute.Max && (parsed < Attribute.Min || parsed > Attribute.Max))
            {
                errorMessage = $"{Attribute.DisplayName} must be between {Attribute.Min} and {Attribute.Max}.";
                return false;
            }

            normalizedValue = parsed;
            return true;
        }

        private bool TryValidateCheckBox(object? value, out object? normalizedValue, out string? errorMessage)
        {
            normalizedValue = null;
            errorMessage = null;

            if (value is bool flag)
            {
                normalizedValue = flag;
                return true;
            }

            errorMessage = $"{Attribute.DisplayName} must be true or false.";
            return false;
        }
    }
}
