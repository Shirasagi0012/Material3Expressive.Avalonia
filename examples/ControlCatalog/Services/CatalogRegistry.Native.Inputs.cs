using ControlCatalog.Models;
using ControlCatalog.Pages.Native;

namespace ControlCatalog.Services;

public sealed partial class CatalogRegistry
{
    private CatalogNavGroup NativeInputs() =>
        new("native.inputs", "Inputs & Selection",
        [
            new("native.textbox", TextFieldPageId, "TextBox", "Filled and Outlined text fields", AnchorId: "native-textbox", IsSharedEntry: true,
                SearchKeywords: ["textfield", "input"]),
            new("native.password-textbox", SecureTextFieldPageId, "TextBox (Password)", "Native password field theme", AnchorId: "password-textbox", IsSharedEntry: true,
                SearchKeywords: ["password", "secure"]),
            Page(new("native.combo-box", "combo-box", "ComboBox", "Native dropdown selection",
                SearchKeywords: ["select", "dropdown"]),
                "Choose one item from a dropdown field.", HeroArtworkKind.Native,
                "src/Material3Expressive/Components/ComboBox/README.md", _ => new ComboBoxPage()),
            Page(new("native.auto-complete-box", "auto-complete-box", "AutoCompleteBox", "Text entry with suggestions",
                SearchKeywords: ["autocomplete", "suggestions", "filter"]),
                "Complete a text entry from matching suggestions.", HeroArtworkKind.Native,
                "src/Material3Expressive/Components/AutoCompleteBox/README.md", _ => new AutoCompleteBoxPage()),
            Page(new("native.numeric-up-down", "numeric-up-down", "NumericUpDown", "Numeric input and ButtonSpinner",
                SearchKeywords: ["spinner", "number"]),
                "Edit a number by typing or stepping through allowed values.", HeroArtworkKind.Native,
                "src/Material3Expressive/Components/NumericUpDown/README.md", _ => new NumericUpDownPage()),
            Page(new("native.checkbox", "checkbox", "CheckBox", "Tri-state check box"),
                "Mark independent choices or represent a mixed selection.", HeroArtworkKind.Native,
                "src/Material3Expressive/Components/CheckBox/README.md", _ => new CheckBoxPage()),
            Page(new("native.radio-button", "radio-button", "RadioButton", "Single-choice radio button"),
                "Choose one option within a group.", HeroArtworkKind.Native,
                "src/Material3Expressive/Components/RadioButton/README.md", _ => new RadioButtonPage()),
            Page(new("native.switch", "switch", "ToggleSwitch", "On/off switch"),
                "Turn a setting on or off.", HeroArtworkKind.Native,
                "src/Material3Expressive/Components/Switch/README.md", _ => new ToggleSwitchPage()),
            new("native.slider", SliderPageId, "Slider", "Single-thumb slider", AnchorId: "native-slider", IsSharedEntry: true),
            Page(new("native.datetime-picker", "native-datetime-picker", "DatePicker / TimePicker", "Native wheel and calendar pickers",
                SearchKeywords: ["calendar", "date", "time"]),
                "Collect dates and times with native Avalonia pickers.", HeroArtworkKind.Native,
                "src/Material3Expressive/Components/DateTimePicker/README.md", _ => new NativePickersPage(),
                title: "Native Pickers")
        ]);
}
