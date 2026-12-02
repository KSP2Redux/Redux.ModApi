using System;
using System.Collections.Generic;
using DebugTools.Runtime.Controllers;
using DebugTools.Runtime.Controllers.FlightTools;
using DebugTools.Runtime.Controllers.VesselTools;
using DebugTools.Utils;
using KSP.Game;
using SpaceWarp2.API.Logging;
using UnityEngine;
using ILogger = SpaceWarp2.API.Logging.ILogger;
using ReduxManager = Redux.ReduxManager;

// ReSharper disable once CheckNamespace
namespace DebugTools
{
    public class DebugToolsPlugin : KerbalMonoBehaviour
    {
        internal const string VesselScienceWindowName = "VesselScienceWindow";
        internal const string TeleportBookmarksWindowName = "TeleportBookmarksWindow";
        internal const string KerbalRosterWindowName = "KerbalRosterToolWindow";
        internal const string FlightToolsWindowName = "FlightToolsWindow";
        internal const string TerrainDebugWindowName = "TerrainDebugWindow";

        private static readonly Dictionary<string, BaseWindowController> _windows = new();
        private static readonly Dictionary<string, Action<bool>> _windowSetters = new();
        private static readonly Dictionary<string, bool> _pendingOpenStates = new();
        private static readonly HashSet<string> _loadingWindows = new();
        private static DebugWindowController? DebugWindowController { get; set; }

        internal static ILogger Logger;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        public static void AttachToReduxManager()
        {
            // With Domain Reload disabled this runs on every Play Mode enter, so reset static
            // state (UDR0002) and re-subscribe idempotently to the static event (UDR0003).
            DebugWindowController = null;
            _windows.Clear();
            _windowSetters.Clear();
            _pendingOpenStates.Clear();
            _loadingWindows.Clear();
            Logger = null;
            ReduxManager.OnInitialized -= PreInitialize;
            ReduxManager.OnInitialized += PreInitialize;
        }

        private static void PreInitialize()
        {
            Logger = LogManager.GetLogger("Debug Tools");
            Logger.LogInfo("Pre-initialized");
        }

        /// <summary>
        /// Runs when the mod is first initialized.
        /// </summary>
        public static void Initialize()
        {
            if (!Application.isPlaying) return;

            Configuration.Initialize(ReduxManager.ReduxCoreConfig);

            UITKHelper.LoadUxml("DebugWindow", uxml =>
            {
                // Create main debug window
                var debugWindow = UITKHelper.CreateWindowFromUxml(uxml, "DebugWindow");
                // Add a controller for the UI to the window's game object
                DebugWindowController = debugWindow.gameObject.AddComponent<DebugWindowController>();
                DebugWindowController.IsWindowOpen = false;

                CreateDebugWindows();
                DebugWindowController.RegisterToggle("VFXTestSuite", "VFX Test Suite",
                    evt => GameManager.Instance.Game.VFXTestSuiteDialog.IsVisible = evt.newValue);
                DebugWindowController.RegisterToggle("FXDebugTools", "FX Debug Tools",
                    evt => GameManager.Instance.Game.FXDebugTools.IsVisible = evt.newValue);
            });
        }

        internal static bool TryToggleWindow(string windowName)
        {
            if (DebugWindowController == null ||
                !DebugWindowController.WindowToggles.TryGetValue(windowName, out var toggle))
                return false;

            if (_windows.TryGetValue(windowName, out var window) && window != null)
            {
                bool nextOpen = !window.IsWindowOpen;
                window.IsWindowOpen = nextOpen;
                toggle.SetValueWithoutNotify(nextOpen);
                return true;
            }

            if (!_windowSetters.TryGetValue(windowName, out var setter))
                return false;

            bool pendingOpen = !(_pendingOpenStates.TryGetValue(windowName, out bool current) && current);
            toggle.SetValueWithoutNotify(pendingOpen);
            setter(pendingOpen);
            return true;
        }

        private static void CreateDebugWindow<T>(string windowName, string toggleLabel) where T : BaseWindowController
        {
            if (DebugWindowController == null) return;

            _windowSetters[windowName] = open => SetWindowOpen<T>(windowName, open);
            DebugWindowController.RegisterToggle(windowName, toggleLabel,
                evt => SetWindowOpen<T>(windowName, evt.newValue));
        }

        private static void SetWindowOpen<T>(string windowName, bool open) where T : BaseWindowController
        {
            if (_windows.TryGetValue(windowName, out var existing) && existing != null)
            {
                existing.IsWindowOpen = open;
                return;
            }

            _pendingOpenStates[windowName] = open;
            if (!open || !_loadingWindows.Add(windowName))
                return;

            // Create debug sub-windows only when first opened so closed windows own no panels or controllers.
            UITKHelper.LoadUxml(windowName, uxml =>
            {
                _loadingWindows.Remove(windowName);
                if (DebugWindowController == null) return;

                var window = UITKHelper.CreateWindowFromUxml(uxml, windowName);
                var controller = window.gameObject.AddComponent<T>();
                _windows[windowName] = controller;
                controller.CloseButton.clicked += () =>
                {
                    controller.IsWindowOpen = false;
                    if (DebugWindowController != null &&
                        DebugWindowController.WindowToggles.TryGetValue(windowName, out var toggle))
                    {
                        toggle.SetValueWithoutNotify(false);
                    }
                };

                bool shouldOpen = _pendingOpenStates.TryGetValue(windowName, out bool pending) && pending;
                controller.IsWindowOpen = shouldOpen;
                if (DebugWindowController.WindowToggles.TryGetValue(windowName, out var windowToggle))
                {
                    windowToggle.SetValueWithoutNotify(shouldOpen);
                }
            });
        }

        private static void CreateDebugWindows()
        {
            // Vessel tools window
            CreateDebugWindow<VesselToolsWindowController>("VesselToolsWindow", "Vessel Tools");
            // Flight tools window
            CreateDebugWindow<FlightToolsWindowController>(FlightToolsWindowName, "Flight Tools");
            // Joints tools window
            CreateDebugWindow<JointsToolsWindowController>("JointsToolsWindow", "Joints Tools");
            // Quick actions window
            CreateDebugWindow<QuickSwitchWindowController>("QuickSwitchWindow", "Quick Switch");
            // Free flight window
            CreateDebugWindow<FreeFlightWindowController>("FreeFlightWindow", "Free Flight");
            // Terrain debug window
            CreateDebugWindow<TerrainDebugWindowController>(TerrainDebugWindowName, "Terrain Debug");
            // Science tools window
            CreateDebugWindow<ScienceToolsWindowController>("ScienceToolsWindow", "Science Tools");
            // Vessel science window
            CreateDebugWindow<VesselScienceWindowController>(VesselScienceWindowName, "Vessel Science");
            // Kerbal roster tools window
            CreateDebugWindow<KerbalRosterToolWindowController>(KerbalRosterWindowName, "Roster Tools");
            // Teleport bookmarks window
            CreateDebugWindow<TeleportBookmarksWindowController>(TeleportBookmarksWindowName, "Teleport Bookmarks");
            // Resource scanning window
            CreateDebugWindow<ResourceScanDebugWindowController>("ResourceScanDebugWindow", "Resource Scanning");
            // Missions debug window
            CreateDebugWindow<MissionsDebugWindowController>("MissionsDebugWindow", "Missions");
        }
    }
}