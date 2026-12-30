using System.Globalization;
using System.Numerics;
using Meitou.Data.Ui;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;

namespace PersonalityQuirks;

internal sealed class QuirksUi(Options options, Func<string, string> tr) : IUiExtension
{
    public string Id => "personality-quirks-meitou";
    private TraitView? _view;

    public void Install(ModContext context)
    {
        context.AddUi(this);
        context.AddFrame(frame => _view = frame.Snapshot.Extra<TraitView>());
        context.AddStatsContent(Stats);
        NativeStats.Install(context.Harmony, this);
    }

    public void Register(UiRegistration registration) => registration.AddCharacterPanelLines(Lines);

    private IReadOnlyList<UiCharacterLine> Lines(UiCharacterContext context)
    {
        if (context.Snapshot.Extra<TraitView>()?.Traits.TryGetValue(context.Id, out var trait) != true) return [];
        var name = tr(trait.Name);
        return [new(tr("Personality"), name, Tooltip: name + "\n" + Effects(trait))];
    }

    internal bool Find(CharacterId id, out Trait trait)
    {
        trait = default;
        return _view?.Traits.TryGetValue(id, out trait) == true;
    }

    internal string Translate(string text) => tr(text);
    internal Options Settings => options;

    internal string Effects(Trait trait)
    {
        var passive = tr(trait.Passive(options));
        var detail = trait.Detail(options, tr);
        return tr(trait.Quirk) + "\n" + passive + (detail == passive ? "" : "\n" + detail);
    }

    // Use the empty strip below the attributes frame. Kenshi Origins uses the frame itself.
    internal void Stats(CharacterId id, List<UiControl> controls)
    {
        if (_view?.Traits.TryGetValue(id, out var trait) != true ||
            controls.FirstOrDefault(c => c.Name == "AttributesPanel") is not { Bounds: var panel } ||
            controls.FirstOrDefault(c => c.Name == "lbDescription") is not { Bounds: var description }) return;

        float scale = panel.Width / 235;
        float top = panel.Y + panel.Height + 13 * scale;
        float room = description.Y - top - 3 * scale;
        if (scale <= 0 || room < 44 * scale) return;
        var heading = new UiRect(panel.X, top, panel.Width, 22 * scale);
        var body = new UiRect(panel.X, top + heading.Height, panel.Width, room - heading.Height);
        Add("name", heading, tr("Personality") + " · " + tr(trait.Name), 15, "#634628");
        Add("effects", body, tr(trait.Quirk) + "\n" + tr(trait.Passive(options)), 13, "#38291D");

        void Add(string name, UiRect area, string text, int pixels, string colour)
        {
            controls.Add(new("personality-quirks." + name, "TextBox", area, text, "", "", true, new Dictionary<string, string>
            {
                ["TextAlign"] = "Left Top", ["WordWrap"] = "true", ["TextColour"] = colour,
                ["FontPixels"] = Math.Max(8, (int)(pixels * scale)).ToString(CultureInfo.InvariantCulture)
            }, Vector4.Zero, Pickable: false, Clip: area));
        }
    }
}
