# SecureTextField

`SecureTextField` 在原生 TextBox 编辑能力上提供末字符短暂显示、密码显示模式和导出保护。
标签、错误、前后图标等使用 [TextField](../TextField/README.md) 的装饰入口。
先完成[公共接入](../../../../docs/GETTING_STARTED.md)。

## 基础用法

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia">
  <m3:SecureTextField Text="{Binding Password, Mode=TwoWay}"
                      m3:MaterialTextField.Label="密码"
                      PlaceholderText="请输入密码" />
</UserControl>
```

假设 DataContext 提供可写 Password；编译绑定需提供对应 `x:DataType`。
默认使用 Filled 外观和 `System` 模式。桌面端立即用 `•` 遮蔽新输入的字符。
需要将最后输入的单个字符显示 1500ms 时，显式设置 `TextObfuscationMode="RevealLastTyped"`。

## 由应用持有编辑状态

需要跨模板保留选区或由应用撤销时，可以传入一个专用的 `TextFieldState`。未设置时原有 `Text` 绑定和原生撤销保持可用。只选择一种数据源。

```csharp
var pin = new TextFieldState();
var field = new SecureTextField
{
    EditingState = pin,
    TextObfuscationMode = TextObfuscationMode.Hidden,
    InputTransformation = TextFieldInputTransformation.MaxLength(6)
};
field.EditingState = null; // 退出该账号并清空控件
pin.ClearText();
pin.UndoState.ClearHistory();
```

`EditingState` 及其撤销记录含有明文。不要把状态传给普通文本框，不要保存快照、记录日志或写入应用恢复数据。移除绑定只清空控件，调用方仍负责清理持有的状态。清理无法保证运行时已经回收旧字符串。

外部状态拥有已提交的文本、带方向的选区和撤销栈。调用 `field.Undo()`、`field.Redo()` 或 `pin.UndoState`，避免通过基类 `TextBox` 调用非虚的撤销方法。换用其他状态会清除当前组合输入和揭示。本轮授权下，过滤或剪贴板读取期间外部更新同一份状态也会让旧提案失效。与普通框共享[编辑同步规则](../TextField/INTERNALS.md#输入转换与原生编辑路径)。设为 `null` 后恢复原生撤销及原来的 `UndoLimit`。

## 变体与属性

```xml
<m3:SecureTextField Theme="{StaticResource MaterialOutlinedSecureTextFieldTheme}"
                    TextObfuscationMode="Hidden" PasswordChar="*"
                    m3:MaterialTextField.Label="PIN" />
```

`TextObfuscationMode` 可选 `System`（默认）、`RevealLastTyped`、`Hidden`、`Visible`。
`Hidden` 总是遮蔽，`Visible` 显示全部内容。所有模式都限制复制、剪切和自动化读取。
`PasswordChar` 定义遮蔽字符。`SecureTextField` 以 `TextObfuscationMode` 选择显示方式，不使用继承的 `RevealPassword`。

最后输入只揭示一次增加一个 UTF-16 单元且结束后无选区的用户编辑；一次粘贴多个字符会隐藏正在揭示的字符。
本轮授权修正原生 `MaxLength` 截断代理对的问题。键入、粘贴和自动化替换都只保留放得下的完整前缀，余量不足时不替换选区。整次拒绝和旧版回退见 [TextField](../TextField/README.md)。
同一位置的单字符替换沿用原截止时间；新位置输入重新计时。失焦、卸载、动画作用域结束或切至 Hidden/Visible 清除正在揭示的位置。
本轮授权下，用户用方向键、鼠标或全选快捷键改变选区时也会结束末字符显示。应用直接设置选区不延长原有计时。
调用方无需安装空过滤器。旧版本回退后若要求立即遮蔽，请使用 `Hidden`。
本轮授权调整了默认显示。程序替换 `Text` 或外部状态的文字会立即结束揭示。在补充字符后键入时，只显示这次接受的单个 UTF-16 单元。撤销不会把原位置的其他字符显示出来。
依赖程序填充后短暂显示的界面请改用单独的填写成功提示。滚回旧版时，用 `Hidden` 避免替换文字或补充字符后的偏移误显。
Text、选区、最大长度、只读、撤销/重做仍由原生编辑器拥有。

## 内容槽与定制

使用 `MaterialTextField.Label`、`LeadingIcon`、`TrailingIcon`、Prefix/Suffix、SupportingText 和各自模板，
两类外观可继续覆盖 TextField Token 和 Shape。Catalog 的显示按钮切换至 `Visible`，再次点击时 Filled 恢复 `RevealLastTyped`，Outlined 恢复 `System`。
`SecureTextField` 始终保留单行、不换行、复制/剪切限制及密码 IME 提示；输入法仍可提交和显示组合输入，无法读取 surrounding text。
RevealLastTyped 下，无选区且处于焦点的可编辑密码框可短暂显示一个 UTF-16 单元的预编辑文字。同一位置替换沿用原 1500ms 截止时间。多个单元、取消或清除预编辑立即遮蔽；随后提交的文字按一次新的用户输入处理。Hidden 下组合文字始终遮蔽。
自动化 Value 读取为空字符串，值变化不发布原文；只读和禁用时拒绝自动化写入。

### 旧安全主题迁移（本轮授权）

旧 `<TextBox Theme="{StaticResource MaterialFilledSecureTextFieldTheme}">` 的原生自动化对象会把当前显示文字作为 Value 返回。
因此安全策略生效期间，原生 TextBox 固定使用接入时的非空遮蔽字符（缺省为 •）并关闭 `RevealPassword`。
遮蔽后的长度仍能读到。请在写入密码前启用保护，先清空敏感文本再移除保护。移除后原生属性恢复绑定的当前值。
本轮授权修复了切换时的重复注册。设置遮蔽字符或恢复绑定期间，回调可再次修改 `IsSecure`。外层调用返回后以最后的选择为准。旧版请把第二次切换延后到当前回调返回之后。

需要显示密码、动态切换遮蔽字符或隐藏长度时，请使用 `<m3:SecureTextField>`，保留 Theme、Text 绑定和装饰。
将显示开关绑定到 `TextObfuscationMode`，或在事件里更新它。

```csharp
password.TextObfuscationMode = show.IsChecked == true
    ? TextObfuscationMode.Visible : TextObfuscationMode.Hidden;
```

已有共享草稿的 `StateTextField` 也可使用安全主题和布尔 `RevealPassword`。该组合沿用原生逐 UTF-16 单元的遮蔽，不提供末字符揭示。
回退到旧版本时使用专用 `SecureTextField` 或固定隐藏，避免原生显示开关导出明文。
输入法客户端、剪贴板和应用内可读取的 `Text` 是不同的通道。应用仍需保护内存中的原文、草稿和历史。

## 键盘与排版

键盘选项使用 Avalonia 的 `TextInputOptions`。默认提示密码键盘，数字 PIN 可设置 `ContentType="Pin"`。其他类型回落到 Password。键盘提示不限制应用粘贴或程序写入，请用 `InputTransformation` 检查数字规则。

```xml
<m3:SecureTextField xmlns:input="using:Avalonia.Input.TextInput"
                    input:TextInputOptions.ContentType="Pin"
                    input:TextInputOptions.ReturnKeyType="Done"
                    ShowKeyboardOnFocus="False" />
```

可用 `TextInputOptions.SetLocaleHints(field, ["zh-CN"])` 指定输入语言。控件始终使用单行、敏感输入、关闭建议和自动大写。设置 `ShowKeyboardOnFocus="False"` 后，焦点本身不会建立 IME 客户端。点按或在聚焦后调用 `field.RequestKeyboard()` 可激活本次输入，失焦后恢复延迟。平台不一定显示软键盘。只通过系统键盘输入的应用通常应使用默认值。

在 `TextLayoutChanged` 回调中，可用 `args.Size`、`args.FirstBaseline` 和 `args.Layout` 检查呈现器的实际布局。布局只供回调内同步读取。它可能包含当前可见字符，勿缓存或记录。遮蔽补充字符时，单个遮蔽字形仍可占两个原文 UTF-16 单元。

## 桌面返回键动作

用 Avalonia 的 `TextInputOptions.ReturnKeyType` 配置两种外观。Next / Previous 默认移动焦点，Done 消费 Enter 并保留焦点。Go / Send / Search 可由应用订阅；未订阅时允许父级继续处理。Default / Return 不触发自定义回调。处理器中可按需调用 `PerformDefaultAction()` 继续默认操作。

```xml
<m3:SecureTextField xmlns:input="using:Avalonia.Input.TextInput"
                    input:TextInputOptions.ReturnKeyType="Next"
                    Name="Password" />
```

```csharp
MaterialTextField.SetKeyboardActionHandler(Password, (_, action) =>
{
    if (CanContinue()) action.PerformDefaultAction();
});
```

只读输入框保留原生按键路由。动作事件只提供动作类型。宿主直接收到 IME 动作时可调用 `MaterialTextField.PerformKeyboardAction(field, action)` 并读取是否已处理。平台已经合成为 Enter 时无需再次派发。Catalog 的两个密码框演示 Enter 移动焦点及提交反馈。

## 使用限制与注意事项

`SecureTextField` 按 Unicode 代码点遮蔽，补充字符显示一个遮蔽符。CaretIndex 和选区仍使用原生 UTF-16 索引。
本轮授权修复自定义遮蔽字符与显示中的字母组成连字时，光标跳过字符、Delete 多删的问题。调用方无需手工拆分连字。
旧版本请使用默认的 `•` 遮蔽符，避免产生这种连字。
密码的输入过滤器只处理文字和选区。即使外部草稿原来带样式，密码遮蔽与过滤器都不显示这些区间，
过滤器调用 `AddStyle` 仍会抛出异常。已存在的区间随已接受的文字编辑移动，以免越界。
密码字段不要和普通预览共用草稿。

可通过 `InputTransformation` 在密码写入 `Text` 和决定揭示字符前筛选用户编辑。Catalog 的六位 PIN 对键入、粘贴和自动化写入使用同一数字规则。应用直接设置 `Text` 及原生撤销、重做沿用已有编辑行为。
真实系统输入法、剪贴板、触控及屏幕阅读器客户端未经完整桌面验收。
TextField 原有的原生编辑、自动高度和标签动画边界同样适用，详见 [INTERNALS.md](INTERNALS.md)。
不要把实际密码写入日志、示例或验证报告。

运行 `dotnet run --project src/Material3Expressive.Catalog -- --secure-text-fields` 查看
[Catalog 示例](../../../Material3Expressive.Catalog/SecureTextFieldDemo.axaml)。

### 单行高度迁移（本轮授权）

自动高度会给实际首行保留空间。使用 Roboto、16 DIP 字号、24 DIP 行高和 4 倍缩放时，默认无标签空字段从 56 DIP 增至 57.5 DIP，输入普通拉丁字母后仍为 56 DIP。依赖固定行高的表单可设置 `Height="56"` 或 `MaxHeight="56"`，较大的字形可能受限。多行输入不受此调整影响。

安全模式和状态式单行编辑器使用同样的滚动方向。输入过长时水平滚动，隐藏滚动条，关闭纵向滚动。原生 `TextBox` 退出安全模式后恢复调用方当前绑定。依赖模板部件类型的代码请看 [TextField 高度迁移](../TextField/README.md#单行高度迁移本轮授权)。
