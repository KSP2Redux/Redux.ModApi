using System;
using System.Linq;
using System.Reflection;
using UitkForKsp2.API;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace UitkForKsp2.Panel;

internal static class PanelFactory
{
    // KSP2's UI layer. UI Toolkit sits below the game assembly, so it cannot use the game's layer constants.
    private const int UI_LAYER = 5;

    private static readonly MethodInfo ApplyPanelSettings = typeof(PanelSettings).GetMethod(
        "ApplyPanelSettings",
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
    )!;

    private static readonly PropertyInfo PanelProperty = typeof(PanelSettings).GetProperty(
        "panel",
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
    )!;

    private static readonly PropertyInfo SelectableGameObjectProperty = PanelProperty.PropertyType.GetProperty(
        "selectableGameObject",
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
    )!;

    private static readonly PropertyInfo? IsInitializedProperty = typeof(PanelSettings).GetProperty(
        "isInitialized",
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
    );

    private static readonly FieldInfo? AttachedPanelComponentsListField = typeof(PanelSettings).GetField(
        "m_AttachedPanelComponentsList",
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
    );

    private static readonly FieldInfo? AttachedComponentsField = AttachedPanelComponentsListField?.FieldType.GetField(
        "m_AttachedPanelComponents",
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
    );

    private static readonly MethodInfo? DisposePanelMethod = typeof(PanelSettings).GetMethod(
        "DisposePanel",
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
    );

    /// <summary>
    /// Creates a per-window <see cref="PanelSettings"/> instance (a clone of the scaled or fixed template). Each
    /// window owns its PanelSettings so it can set its own <c>sortingOrder</c>, which is what controls z-order both
    /// among UITK panels and relative to uGUI canvases. The instance is destroyed by <see cref="PanelSettingsOwner"/>
    /// when the window is destroyed, and tracked by <see cref="UitkForKsp2Plugin"/> so it is rescaled on resolution
    /// changes.
    /// </summary>
    public static PanelSettings CreateForWindow(WindowOptions options)
    {
        #if UNITY_EDITOR
        PanelSettings baseAsset = AssetDatabase.FindAssets("t:PanelSettings KerbalPanelSettings")
            .Select(AssetDatabase.GUIDToAssetPath)
            .Select(AssetDatabase.LoadAssetAtPath<PanelSettings>)
            .First(ps => ps.name == (options.UseStockScale ? "KerbalPanelSettings" : "FixedKerbalPanelSettings"));
        #else
        PanelSettings baseAsset = options.UseStockScale
            ? UitkForKsp2Plugin.PanelSettings
            : UitkForKsp2Plugin.FixedPanelSettings;
        #endif

        PanelSettings panelSettings = UnityObject.Instantiate(baseAsset)!;

        string name = options.WindowId ?? Guid.NewGuid().ToString();
        panelSettings.name = $"PS[{(options.UseStockScale ? "Scaled" : "Fixed")}]::{name}";
        UitkForKsp2Plugin.ConfigurePanelSettings(panelSettings, options.UseStockScale);
        UitkForKsp2Plugin.RegisterRuntimePanelSettings(panelSettings, options.UseStockScale);

        return panelSettings;
    }

    public static bool IsPanelInitialized(PanelSettings? panelSettings)
    {
        if (panelSettings == null || IsInitializedProperty == null)
        {
            return false;
        }

        return IsInitializedProperty.GetValue(panelSettings) is true;
    }

    public static void DisposePanelIfUnused(PanelSettings? panelSettings)
    {
        if (panelSettings == null || !IsPanelInitialized(panelSettings) || DisposePanelMethod == null)
        {
            return;
        }

        if (HasAttachedComponents(panelSettings))
        {
            return;
        }

        DisposePanelMethod.Invoke(panelSettings, Array.Empty<object>());
    }

    private static bool HasAttachedComponents(PanelSettings panelSettings)
    {
        object? componentList = AttachedPanelComponentsListField?.GetValue(panelSettings);
        if (componentList == null)
        {
            return false;
        }

        return AttachedComponentsField?.GetValue(componentList) is System.Collections.ICollection { Count: > 0 };
    }

    public static void Apply(PanelSettings panelSettings)
    {
        if (panelSettings == null || !IsPanelInitialized(panelSettings))
        {
            return;
        }

        ApplyPanelSettings.Invoke(panelSettings, Array.Empty<object>());
        object panel = PanelProperty.GetValue(panelSettings);
        if (panel == null)
        {
            return;
        }

        var go = SelectableGameObjectProperty.GetValue(panel) as GameObject;
        if (go == null)
        {
            return;
        }

        go.layer = UI_LAYER;
    }
}