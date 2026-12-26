using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Interop;
using MexicoPlus.Core;

namespace MexicoPlus.Revit.UI
{
    public enum TableAction { None, Select, Isolate }

    /// <summary>Tableau interactif : recherche, tri, prix unitaires, sélection et exports.</summary>
    public partial class TableWindow : Window
    {
        private readonly ReportTable _report;
        private readonly DataTable _data = new DataTable();

        public TableWindow(ReportTable report, IntPtr owner)
        {
            InitializeComponent();
            new WindowInteropHelper(this).Owner = owner;
            _report = report;
            Title = "MEXICO PLUS : " + report.Title;
            Header.Text = report.Title;

            for (var c = 0; c < report.Columns.Length; c++)
            {
                var numeric = report.Rows.Count > 0 && report.Rows.All(r => r[c] is double || r[c] is int || r[c] is long);
                _data.Columns.Add("c" + c, numeric ? typeof(double) : typeof(string));
                var binding = new Binding("c" + c);
                if (numeric) { binding.StringFormat = "0.###"; binding.ConverterCulture = System.Globalization.CultureInfo.GetCultureInfo("fr-FR"); binding.UpdateSourceTrigger = UpdateSourceTrigger.LostFocus; }
                Data.Columns.Add(new DataGridTextColumn { Header = report.Columns[c], Binding = binding, IsReadOnly = c != report.PriceColumn });
            }
            _data.Columns.Add("index", typeof(int));
            for (var r = 0; r < report.Rows.Count; r++)
            {
                var values = report.Rows[r].Select((v, c) => _data.Columns[c].DataType == typeof(double)
                    ? (object)Convert.ToDouble(v) : ReportTable.Format(v)).Concat(new object[] { r }).ToArray();
                _data.Rows.Add(values);
            }
            if (report.PriceColumn >= 0)
                _data.ColumnChanged += (s, e) =>
                {
                    if (e.Column.Ordinal != report.PriceColumn) return;
                    var price = e.Row[report.PriceColumn] is double p ? p : 0;
                    e.Row[report.TotalColumn] = price * (double)e.Row[report.QuantityColumn];
                    Refresh();
                };
            Data.ItemsSource = _data.DefaultView;
            var hasElements = report.Ids.Any(i => i.Length > 0);
            SelectButton.IsEnabled = IsolateButton.IsEnabled = hasElements;
            Refresh();
        }

        public TableAction Action { get; private set; }
        public List<long> SelectedIds { get; private set; } = new List<long>();

        private void Refresh()
        {
            var text = _data.DefaultView.Count + " ligne(s)";
            if (_report.TotalColumn >= 0)
                text += "   Total : " + _data.Rows.Cast<DataRow>().Sum(r => r[_report.TotalColumn] is double d ? d : 0).ToString("N0");
            Status.Text = text;
        }

        private void OnSearch(object sender, TextChangedEventArgs e)
        {
            var term = Search.Text.Replace("'", "''").Replace("[", "[[]").Replace("*", "[*]").Replace("%", "[%]");
            _data.DefaultView.RowFilter = term.Length == 0 ? "" : string.Join(" OR ",
                Enumerable.Range(0, _report.Columns.Length).Select(c => "CONVERT(c" + c + ", 'System.String') LIKE '%" + term + "%'"));
            Refresh();
        }

        // Lignes sélectionnées, ou toutes les lignes affichées si rien n'est sélectionné.
        private void Finish(TableAction action)
        {
            var rows = Data.SelectedItems.OfType<DataRowView>().ToList();
            if (rows.Count == 0) rows = _data.DefaultView.Cast<DataRowView>().ToList();
            SelectedIds = rows.SelectMany(r => _report.Ids[(int)r["index"]]).Distinct().ToList();
            Action = action;
            DialogResult = true;
        }

        private void OnSelect(object sender, RoutedEventArgs e) => Finish(TableAction.Select);
        private void OnIsolate(object sender, RoutedEventArgs e) => Finish(TableAction.Isolate);
        private void OnExcel(object sender, RoutedEventArgs e) => Export("Excel (*.xlsx)|*.xlsx", XlsxWriter.Write);
        private void OnPdf(object sender, RoutedEventArgs e) => Export("PDF (*.pdf)|*.pdf", PdfTableWriter.Write);

        private void Export(string filter, Action<Stream, ReportTable> write)
        {
            Data.CommitEdit(DataGridEditingUnit.Row, true);
            var dialog = new Microsoft.Win32.SaveFileDialog { Filter = filter, FileName = _report.Title.Replace('/', ' ').Replace(':', ' ') };
            if (dialog.ShowDialog(this) != true) return;
            // Exporte les lignes affichées, avec les prix saisis.
            var copy = new ReportTable(_report.Title, _report.Columns)
            { QuantityColumn = _report.QuantityColumn, PriceColumn = _report.PriceColumn, TotalColumn = _report.TotalColumn };
            foreach (DataRowView row in _data.DefaultView)
                copy.Add(null, Enumerable.Range(0, _report.Columns.Length).Select(c => row[c] is DBNull ? (object)0.0 : row[c]).ToArray());
            try
            {
                using (var stream = File.Create(dialog.FileName)) write(stream, copy);
                MessageBox.Show(this, "Fichier enregistré.", "MEXICO PLUS");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                MessageBox.Show(this, "Écriture impossible : " + ex.Message, "MEXICO PLUS", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }
}
