using CoopVision.Config;
using CoopVision.Core;
using CoopVision.UI;
using CoopVision.Util;
using Godot;
using MegaCrit.Sts2.Core.Modding;

namespace CoopVision;

[ModInitializer("Initialize")]
public static class ModEntry
{
    private static bool _initialized;
    private static CoopVisionOverlay? _overlayInstance;

    public static void Initialize()
    {
        if (_initialized) return;
        _initialized = true;

        try
        {
            string assemblyPath = typeof(ModEntry).Assembly.Location;
            string modDir = string.IsNullOrWhiteSpace(assemblyPath)
                ? Path.Combine(AppContext.BaseDirectory, "mods", "CoopVision")
                : Path.GetDirectoryName(assemblyPath)!;

            ModLog.Initialize(modDir);
            var config = ModConfig.Load(modDir);

            var missingBindings = Sts2ReflectionBridge.VerifyBindings();
            if (missingBindings.Count == 0)
            {
                ModLog.Info("All STS2 reflection bindings verified (0 missing). Zero Harmony patches applied for maximum CombatSolver/Multiplayer compatibility.");
            }
            else
            {
                ModLog.Info($"Warning: {missingBindings.Count} optional reflection bindings missing: {string.Join(", ", missingBindings)}");
            }

            Callable.From(() => AttachOverlay(config)).CallDeferred();
        }
        catch (Exception ex)
        {
            ModLog.ErrorOnce("ModEntryInit", "Failed initializing CoopVision", ex);
        }
    }

    private static int _attachRetries;

    private static void AttachOverlay(ModConfig config)
    {
        try
        {
            if (Engine.GetMainLoop() is not SceneTree tree || tree.Root == null)
            {
                if (_attachRetries++ < 40)
                {
                    _ = Task.Run(async () =>
                    {
                        await Task.Delay(250).ConfigureAwait(false);
                        Callable.From(() => AttachOverlay(config)).CallDeferred();
                    });
                }
                else
                {
                    ModLog.WarnOnce("NoSceneTree", "SceneTree.Root did not become ready within retry window.");
                }
                return;
            }

            if (_overlayInstance != null && GodotObject.IsInstanceValid(_overlayInstance.RootLayer))
                return;

            _overlayInstance = new CoopVisionOverlay(config);
            tree.Root.AddChild(_overlayInstance.RootLayer);
            _overlayInstance.AttachRuntimeHooks(tree);
            ModLog.Info($"CoopVisionOverlay attached to SceneTree.Root via native signals (ToggleHotkey={config.ToggleHotkey}, Shift+F10=SoloPreviewToggle).");
        }
        catch (Exception ex)
        {
            ModLog.ErrorOnce("AttachOverlay", "Failed attaching CoopVisionOverlay to SceneTree", ex);
        }
    }
}
