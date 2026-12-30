using System.Numerics;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Meitou.Data.Ui;
using Meitou.Game.Rendering.Frame;
using Meitou.Game.Rendering.Gpu;
using Meitou.Game.Rendering.Gpu.Core;
using Meitou.Game.Rendering.Ui;
using Meitou.Modding;
using Meitou.Simulation;

static class NativeCheck
{
    public static void Run(CharacterSnapshot lead, Action<bool,string> check)
    {
        Type Game(string name) => typeof(IMod).Assembly.GetType("Meitou.Game." + name, true);
        object Make(string name, params object[] args) => Activator.CreateInstance(Game(name), args);
        object Call(object owner, string name, params object[] args) =>
            AccessTools.Method(owner as Type ?? owner.GetType(), name).Invoke(owner is Type ? null : owner, args);

        var dir = Path.Combine(Environment.GetEnvironmentVariable("KENSHI_PATH"), "data/gui");
        var files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories).GroupBy(Path.GetFileName).ToDictionary(g => g.Key, g => g.First());
        string Resolve(string name) => files.GetValueOrDefault(Path.GetFileName(name));
        var resources = MyGuiResources.Load("kenshi_init.xml", Resolve);
        using var device = VulkanDevice.Create(new VulkanDeviceOptions());
        using var gpu = new GpuContext(device);
        using var renderer = (IDisposable)Make("Rendering.Ui.MeitouUiRenderer", gpu, resources, (Func<string,string>)Resolve, null);
        var input = Make("Ui.Kit.KitInput");
        var canvas = Make("Ui.Kit.KitCanvas", renderer, Make("Ui.Kit.UiTokens"), Make("Ui.Kit.KitMotion"), input);
        var player = RuntimeHelpers.GetUninitializedObject(Game("PlayerInterface"));
        var stats = AccessTools.Property(player.GetType(), "StatsWindow").GetValue(player);
        var selection = AccessTools.Field(stats.GetType(), "SelectedStat");
        var window = Game("Ui.Hud.MeitouStatsWindow");
        var strip = new UiRect(24, 44, 872, 68);
        var bar = new UiRect(24, 128, 872, 232);
        const int width = 920, height = 384;
        using var target = gpu.CreateTexture(new TextureDesc(InternalFormat.Rgba8, width, height,
            Use: TextureUse.ColourTarget | TextureUse.TransferSrc));
        void Frame(float x, float y)
        {
            Call(renderer, "BeginFrame", width, height);
            Call(input, "BeginFrame", new Vector2(x,y), .1f, false, true);
            Call(input, "RegisterOverlayHitArea", new UiRect(0,0,width,height));
            Call(window, "DrawSectionHeader", canvas, Meitou.Localisation.Loc.Language.Code == "es_ES" ? "Atributos" : "Attributes", new UiRect(24,26,872,16), 1f);
            Call(window, "DrawAttributesStrip", canvas, player, lead, strip, 1f);
        }
        Frame(210, 32);
        check((string)selection.GetValue(stats) == "personality-quirks.trait", "Native hover selects personality");
        Call(window, "DrawDetailBar", canvas, player, lead, bar, 1f);
        Call(input, "EndFrame");
        var command = gpu.BeginNative("Native stats preview");
        var targets = PassTargets.Of(target, null);
        command.BeginRendering(targets.Rendering with { Colour = targets.Colour with { Load = LoadOp.Clear, Clear = new ClearColour(.13f,.11f,.09f,1) } });
        command.EndRendering();
        gpu.EndNative(command);
        Call(renderer, "Flush", target);
        gpu.Finish();
        Directory.CreateDirectory("artifacts");
        FramebufferCapture.SavePng(gpu, target, "artifacts/NativeStats.png", width, height);
        Frame(540,32);
        check((string)selection.GetValue(stats) == "personality-quirks.trait", "Origins area does not change selection");
        Call(input, "EndFrame");
        Frame(60, 60);
        check(int.TryParse((string)selection.GetValue(stats), out _), "Hovering an attribute returns to native stats");
        Call(input, "EndFrame");
    }
}
