using System;
using System.Windows;

namespace TABSUnitEditor
{
    public partial class App : Application
    {
        public static void ApplyTheme(string name)
        {
            var dict = new ResourceDictionary
            {
                Source = new Uri("Themes/" + name + ".xaml", UriKind.Relative)
            };
            var merged = Current.Resources.MergedDictionaries;
            merged.Clear();
            merged.Add(dict);
        }
    }
}
