using System.Windows;

namespace TABSUnitEditor
{
    public partial class PromptWindow : Window
    {
        public string Value { get { return ValueBox.Text; } }
        public PromptWindow(string title, string label, string initial)
        {
            InitializeComponent();
            Title = title;
            LabelText.Text = label;
            ValueBox.Text = initial ?? "";
            ValueBox.SelectAll();
            ValueBox.Focus();
        }
        void Ok_Click(object sender, RoutedEventArgs e) { DialogResult = true; }
    }
}
