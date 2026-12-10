using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Chlaemmerli.Content;

namespace Chlaemmerli.Views;

/// <summary>
/// Übersetzt die festen Texte eines Fensters, so wie sie im XAML stehen: Beschriftungen, Menüs, Tooltips und Platzhalter.
/// Beim ersten Mal merkt es sich den hochdeutschen Text, darum klappt auch ein späterer Wechsel der Sprache.
/// Texte, die der Code selbst setzt (etwa die Nachricht in der Blase), gehören in <c>skip</c>.
/// </summary>
internal static class UiTexts
{
    private static readonly AvaloniaProperty[] Properties =
    [
        TextBlock.TextProperty,
        ContentControl.ContentProperty,
        HeaderedSelectingItemsControl.HeaderProperty,
        ToolTip.TipProperty,
        TextBox.PlaceholderTextProperty,
        ComboBox.PlaceholderTextProperty,
        Window.TitleProperty
    ];

    private static readonly ConditionalWeakTable<AvaloniaObject, Dictionary<AvaloniaProperty, string>> Originals = new();

    internal static void Apply(Control root, params Control[] skip)
    {
        var excluded = skip.ToHashSet();
        foreach (var control in Controls(root))
            if (!excluded.Contains(control))
                foreach (var property in Properties)
                    Translate(control, property);
    }

    private static IEnumerable<Control> Controls(Control root)
    {
        foreach (var control in root.GetLogicalDescendants().Prepend(root).OfType<Control>().ToList())
        {
            yield return control;
            // Kontextmenüs hängen erst beim Öffnen im Baum.
            if (control.ContextMenu is { } menu)
                foreach (var item in Controls(menu))
                    yield return item;
        }
    }

    private static void Translate(Control control, AvaloniaProperty property)
    {
        if (!property.OwnerType.IsInstanceOfType(control) && property != ToolTip.TipProperty)
            return;
        var originals = Originals.GetOrCreateValue(control);
        if (!originals.TryGetValue(property, out var german))
        {
            if (control.GetValue(property) is not string { Length: > 0 } text)
                return;
            originals[property] = german = text;
        }
        control.SetValue(property, Texts.L(german));
    }
}
