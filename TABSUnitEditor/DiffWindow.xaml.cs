using System.Collections.Generic;
using System.Windows;
using TABSUnitEditor.Services;

namespace TABSUnitEditor
{
    public partial class DiffWindow : Window
    {
        public DiffWindow(string summary, IList<DiffLine> lines)
        {
            InitializeComponent();
            SummaryText.Text = summary;
            foreach (var l in lines) DiffList.Items.Add(l.Text);
        }
        void Apply_Click(object sender, RoutedEventArgs e) { DialogResult = true; }
    }
}
