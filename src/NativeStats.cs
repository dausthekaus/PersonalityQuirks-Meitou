using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Meitou.Data.Ui;
using Meitou.Modding;
using Meitou.Simulation;

namespace PersonalityQuirks;

// Meitou draws its own stats window, bypassing AddStatsContent. Share its selection
// with the skill rows so the next hovered skill restores the game's normal details.
internal static class NativeStats
{
    private const string Key = "personality-quirks.trait";
    private static readonly ConditionalWeakTable<object, IMeitouCanvas> Adapters = new();
    private static QuirksUi _ui = null!;
    private static PropertyInfo _stats = null!, _input = null!;
    private static FieldInfo _selection = null!;
    private static MethodInfo _hover = null!;
    private static ConstructorInfo _adapter = null!;

    internal static void Install(Harmony harmony, QuirksUi ui)
    {
        _ui = ui;
        var game = typeof(IMod).Assembly;
        var window = game.GetType("Meitou.Game.Ui.Hud.MeitouStatsWindow", true)!;
        var strip = AccessTools.DeclaredMethod(window, "DrawAttributesStrip");
        var args = strip.GetParameters();
        _stats = AccessTools.Property(args[1].ParameterType, "StatsWindow");
        _selection = AccessTools.Field(_stats.PropertyType, "SelectedStat");
        _input = AccessTools.Property(args[0].ParameterType, "Input");
        _hover = AccessTools.Method(_input.PropertyType, "Hovers", [typeof(UiRect)]);
        _adapter = game.GetType("Meitou.Modding.ModKitCanvasAdapter", true)!.GetConstructors().Single();
        harmony.Patch(strip, postfix: new HarmonyMethod(typeof(NativeStats), nameof(Entry)));
        harmony.Patch(AccessTools.DeclaredMethod(window, "DrawDetailBar"),
            prefix: new HarmonyMethod(typeof(NativeStats), nameof(Detail)));
    }

    // Text and buttons only. The image service is never accessed.
    private static IMeitouCanvas Canvas(object canvas) => Adapters.GetValue(canvas,
        static c => (IMeitouCanvas)_adapter.Invoke([c, null]));

    internal static UiRect Bounds(UiRect strip, float scale) =>
        new(strip.X + strip.Width * .17f, strip.Y - 19 * scale, strip.Width * .28f, 17 * scale);

    private static void Entry(object __0, object __1, CharacterSnapshot? __2, UiRect __3, float __4)
    {
        if (__2 is null || !_ui.Find(__2.Id, out var trait)) return;
        var ui = Canvas(__0);
        var stats = _stats.GetValue(__1);
        var rect = Bounds(__3, __4);
        var label = _ui.Translate("Personality") + " · " + _ui.Translate(trait.Name);
        bool hover = (bool)_hover.Invoke(_input.GetValue(__0), [rect])!;
        bool clicked = ui.Button(Key, rect, label, selected: hover || (string?)_selection.GetValue(stats) == Key,
            tooltip: _ui.Effects(trait));
        if (clicked || hover) _selection.SetValue(stats, Key);
    }

    private static bool Detail(object __0, object __1, CharacterSnapshot? __2, UiRect __3, float __4)
    {
        if (__2 is null || (string?)_selection.GetValue(_stats.GetValue(__1)) != Key || !_ui.Find(__2.Id, out var trait))
            return true;
        Draw(Canvas(__0), trait, __3, __4);
        return false;
    }

    internal static void Draw(IMeitouCanvas ui, Trait trait, UiRect box, float s)
    {
        ui.Well(box);
        var tr = _ui.Translate;
        float left = box.X + 16 * s, top = box.Y + 16 * s;
        float middle = box.X + box.Width * .39f;
        float right = middle + 16 * s;
        float available = box.X + box.Width - right - 16 * s;
        ui.Text(tr("Personality"), left, top, 11, ui.Tokens.BrassLight, true);
        ui.Text(tr(trait.Name), left, top + 22 * s, 19, ui.Tokens.PaperLight);
        ui.Rule(left, top + 57 * s, middle - left - 16 * s, true);
        ui.Text(tr("Passive effect"), left, top + 73 * s, 11, ui.Tokens.BrassLight, true);
        float next = top + 95 * s;
        foreach (var effect in tr(trait.Effect).Split(", "))
        {
            ui.Text(effect, left, next, 13, ui.Tokens.PaperLight);
            next += 21 * s;
        }
        if (!_ui.Settings.Stats(trait.Player)) ui.Text(tr("Stat effects disabled"), left, next, 12, ui.Tokens.GreyedBright);
        ui.Fill(new(middle, top, s, box.Height - 32 * s), ui.Tokens.Main with { W = .24f });
        ui.Text(tr("Quirk"), right, top, 11, ui.Tokens.BrassLight, true);
        var description = tr(trait.Description);
        if (trait.Tag == Tag.Fearful)
            description = tr(trait.Behaviour(_ui.Settings)) + "\n" + description;
        float y = top + 24 * s;
        foreach (var paragraph in description.Split('\n'))
        {
            string line = "";
            foreach (var word in paragraph.Split(' '))
            {
                string candidate = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && ui.MeasureText(candidate, 13) > available)
                {
                    ui.Text(line, right, y, 13, ui.Tokens.PaperLight);
                    y += 20 * s;
                    line = word;
                }
                else line = candidate;
            }
            ui.Text(line, right, y, 13, ui.Tokens.PaperLight);
            y += 28 * s;
        }
    }
}
