using Avalonia.Controls;
using ControlCatalog.Models;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Shared;

public partial class SecureTextFieldPage : UserControl
{
    public SecureTextFieldPage()
    {
        InitializeComponent();

        NativeHeading.Tag = new CatalogSectionAnchor("password-textbox", "Native TextBox");
        MaterialHeading.Tag = new CatalogSectionAnchor("secure-textfield", "SecureTextField");

        AccessCode.InputTransformation = TextFieldInputTransformation.MaxLength(6).Then(new(buffer =>
        {
            if (!buffer.ToString().All(char.IsAsciiDigit))
                buffer.RevertAllChanges();
        }));
    }
}
