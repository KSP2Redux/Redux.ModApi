using System.Collections.Generic;
using DebugTools.Utils;
using KSP.Game;
using KSP.Messages;
using UitkForKsp2.API;
using UnityEngine;
using UnityEngine.UIElements;

// ReSharper disable once CheckNamespace
namespace DebugTools.Runtime.Controllers
{
    /// <summary>
    /// Controller for the DebugWindow UI.
    /// </summary>
    public class DebugWindowController : KerbalMonoBehaviour
    {
        // The PanelRenderer component of the window game object
        private PanelRenderer _window;

        private MessageCenter _messageCenter;

        // The elements of the window that we need to access
        private VisualElement _rootElement;
        private VisualElement _content;

        // Debug tool windows toggles
        public Dictionary<string, Toggle> WindowToggles = new();

        // The backing field for the IsWindowOpen property
        private bool _isWindowOpen;
        private bool _hasVisibilityState;

        /// <summary>
        /// The state of the window. Setting this value will open or close the window.
        /// </summary>
        public bool IsWindowOpen
        {
            get => _isWindowOpen;
            set
            {
                if (_hasVisibilityState && _isWindowOpen == value)
                {
                    return;
                }

                _hasVisibilityState = true;
                _isWindowOpen = value;
                if (_rootElement != null)
                {
                    _rootElement.style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
                }

                if (_window == null)
                {
                    return;
                }

                if (value)
                {
                    _window.Show();
                }
                else
                {
                    _window.Hide();
                }
            }
        }

        private void Awake()
        {
            _messageCenter = Game.Messages;
            // The window survives campaign shutdown, so its state subscription must survive too (#1427).
            _messageCenter.PersistentSubscribe<GameStateEnteredMessage>(OnGameStateEntered);
        }

        private void OnDestroy()
        {
            if (_messageCenter != null)
            {
                _messageCenter.Unsubscribe<GameStateEnteredMessage>(OnGameStateEntered);
            }
        }

        /// <summary>
        /// Runs when the window is first created, and every time the window is re-enabled.
        /// </summary>
        private void OnEnable()
        {
            // Get the PanelRenderer component from the game object
            _window = GetComponent<PanelRenderer>();

            // Get the root element of the window.
            // Since we're cloning the UXML tree from a VisualTreeAsset, the actual root element is a TemplateContainer,
            // so we need to get the first child of the TemplateContainer to get our actual root VisualElement.
            VisualElement root = _window.GetWindowRoot();
            if (_rootElement != null && ReferenceEquals(_rootElement, root))
                return;

            _rootElement = root;

            // Center the window by default
            _rootElement.CenterByDefault();

            // Get the close button from the window
            var closeButton = _rootElement.Q<Button>("close-button");
            // Add a click event handler to the close button
            closeButton.clicked += () => IsWindowOpen = false;
            
            // Toggles container
            _content = _rootElement.Q<VisualElement>("content");
            _content.Clear();
            // Existing toggles are registered once, so move them to a rebuilt panel if its root changed.
            foreach (Toggle toggle in WindowToggles.Values)
            {
                _content.Add(toggle);
            }
        }

        public void Update()
        {
            if (Configuration.KeyboardShortcut.Value.Down)
            {
                IsWindowOpen = !IsWindowOpen;
            }
        }

        public void RegisterToggle(string windowName, string toggleLabel, EventCallback<ChangeEvent<bool>> callback)
        {
            WindowToggles[windowName] = new Toggle
            {
                label = toggleLabel
            };
            WindowToggles[windowName].AddToClassList("toggle");
            _content.Add(WindowToggles[windowName]);
            WindowToggles[windowName].RegisterCallback(callback);
        }

        private void OnGameStateEntered(MessageCenterMessage msg)
        {
            if (msg is not GameStateEnteredMessage message) return;
            
            foreach (var toggle in WindowToggles.Values)
                toggle?.SetEnabled((int)message.StateBeingEntered > 2);
        }
    }
}