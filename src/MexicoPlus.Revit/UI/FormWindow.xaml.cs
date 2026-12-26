using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace MexicoPlus.Revit.UI
{
    /// <summary>Saisie, prévisualisation obligatoire, puis application.</summary>
    public partial class FormWindow : Window
    {
        private readonly List<Func<string>> _values = new List<Func<string>>();
        private readonly Func<string[], IEnumerable<string>> _preview;

        public FormWindow(string title, IntPtr owner, IEnumerable<KeyValuePair<string, string>> fields,
                          Func<string[], IEnumerable<string>> preview)
        {
            InitializeComponent();
            new WindowInteropHelper(this).Owner = owner;
            Title = "MEXICO PLUS : " + title;
            Header.Text = title;
            _preview = preview;
            Logo.Source = Images.Load("logo.png");
            foreach (var field in fields)
            {
                Fields.Children.Add(new TextBlock { Text = field.Key, Margin = new Thickness(0, 6, 0, 2), TextWrapping = TextWrapping.Wrap });
                if (field.Value.Contains('|'))
                {
                    var list = new ComboBox { ItemsSource = field.Value.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries), SelectedIndex = 0, Padding = new Thickness(4) };
                    list.SelectionChanged += (s, e) => Invalidate();
                    _values.Add(() => (string)list.SelectedItem ?? "");
                    Fields.Children.Add(list);
                    continue;
                }
                if (field.Key.StartsWith("Clé", StringComparison.Ordinal))
                {
                    var secret = new PasswordBox { Padding = new Thickness(4) };
                    secret.PasswordChanged += (s, e) => Invalidate();
                    _values.Add(() => secret.Password);
                    Fields.Children.Add(secret);
                    continue;
                }
                var box = new TextBox { Text = field.Value, Padding = new Thickness(4), TextWrapping = TextWrapping.Wrap, MaxHeight = 90 };
                box.TextChanged += (s, e) => Invalidate();
                _values.Add(() => box.Text);
                Fields.Children.Add(box);
            }
        }

        private void Invalidate() { ApplyButton.IsEnabled = false; PreviewList.ItemsSource = null; }

        public string[] Values => _values.Select(v => v()).ToArray();

        private void OnPreview(object sender, RoutedEventArgs e)
        {
            try
            {
                PreviewList.ItemsSource = _preview(Values).ToList();
                ApplyButton.IsEnabled = PreviewList.Items.Count > 0;
            }
            catch (Exception ex)
            {
                // Aucune exception ne doit remonter jusqu'à Revit depuis la fenêtre.
                Infrastructure.Log.Write("Prévisualisation : " + ex);
                ApplyButton.IsEnabled = false;
                MessageBox.Show(this, ex.Message, "Saisie à corriger", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void OnApply(object sender, RoutedEventArgs e) => DialogResult = true;
    }

    internal static class Images
    {
        public static BitmapImage Load(string file)
        {
            var path = Path.Combine(Path.GetDirectoryName(typeof(Images).Assembly.Location), "Resources", file);
            if (!File.Exists(path)) return null;
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.UriSource = new Uri(path);
            image.EndInit();
            image.Freeze();
            return image;
        }
    }
}
