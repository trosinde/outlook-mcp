using System.Windows.Markup;

namespace OutlookMcp.Manager.Resources;

/// <summary><c>{res:Text Key}</c> in XAML: the English text from the resources (decision 0018).</summary>
[MarkupExtensionReturnType(typeof(string))]
internal sealed class TextExtension(string key) : MarkupExtension
{
    public TextExtension()
        : this(string.Empty)
    {
    }

    [ConstructorArgument("key")]
    public string Key { get; set; } = key;

    public override object ProvideValue(IServiceProvider serviceProvider) => Strings.Text(Key);
}
