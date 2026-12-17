using System;
using System.Collections.Generic;
using System.Text;
using Bodycam.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Functional runtime uGUI for every framework system: interaction prompt,
    /// health/stamina/battery, objectives, messages, inventory, containers,
    /// examination/documents, computers, CCTV, code panels, pause and game over.
    /// It is intentionally plain and works as a validation UI, not final art.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    [DisallowMultipleComponent]
    public sealed class GameplayHUD : MonoBehaviour
    {
        private static readonly Color PanelColor = new Color(0.04f, 0.05f, 0.06f, 0.92f);
        private static readonly Color ButtonColor = new Color(0.16f, 0.2f, 0.24f, 0.95f);
        private static readonly Color AccentColor = new Color(0.35f, 0.88f, 0.72f, 1f);
        private static readonly Color DangerColor = new Color(0.95f, 0.3f, 0.25f, 1f);
        private static readonly Color MutedColor = new Color(0.72f, 0.77f, 0.8f, 1f);

        public static GameplayHUD Instance { get; private set; }

        [Header("Build")]
        [SerializeField] private bool buildRuntimeUi = true;
        [SerializeField] private int fontSize = 18;
        [SerializeField] private bool showVitalsPanel = false;

        private Font _font;
        private Canvas _canvas;
        private GameObject _hudRoot;
        private GameObject _vitalsRoot;
        private GameObject _inventoryPanel;
        private GameObject _examinePanel;
        private GameObject _computerPanel;
        private GameObject _cctvPanel;
        private GameObject _codePanel;
        private GameObject _pausePanel;
        private GameObject _gameOverPanel;

        private Text _promptName;
        private Text _promptAction;
        private GameObject _promptRoot;
        private Text _healthText;
        private Text _staminaText;
        private Text _batteryText;
        private Text _fearText;
        private Image _healthFill;
        private Image _staminaFill;
        private Text _messageText;
        private Text _objectivesText;
        private Text _crosshairLabel;

        private RectTransform _inventoryList;
        private Text _inventoryTitle;
        private StorageContainer _storage;

        private Text _examineTitle;
        private Text _examineBody;
        private Text _examineFooter;
        private ReadableDocument _document;
        private ExaminationController _examination;

        private Text _terminalTitle;
        private Text _terminalScreen;
        private InputField _terminalInput;
        private ComputerTerminal _terminal;

        private Text _cctvStatus;
        private RawImage _cctvFeed;
        private CameraMonitor _monitor;

        private Text _codeTitle;
        private Text _codeBody;
        private InputField _codeInput;
        private CodeEntryRequest _codeRequest;

        private GameplayPanel _modal = GameplayPanel.None;
        private bool _closing;
        private float _messageUntil;
        private float _nextObjectiveRefresh;
        private readonly List<string> _messages = new List<string>(8);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            if (buildRuntimeUi)
                BuildUi();
        }

        private void OnEnable()
        {
            GameplayEvents.InteractionTargetChanged += OnInteractionTarget;
            GameplayEvents.InteractionPromptChanged += OnInteractionPrompt;
            GameplayEvents.MessageRequested += OnMessage;
            GameplayEvents.UiRequested += OnUiRequest;
            GameplayEvents.ObjectiveStateChanged += OnObjectiveChanged;
            GameplayEvents.PlayerHealthChanged += OnHealthChanged;
            GameplayEvents.PlayerStaminaChanged += OnStaminaChanged;
            GameplayEvents.ItemPickedUp += OnItemChanged;
            GameplayEvents.ItemDropped += OnItemChanged;
            GameplayEvents.GameLoaded += OnGameLoaded;
        }

        private void OnDisable()
        {
            GameplayEvents.InteractionTargetChanged -= OnInteractionTarget;
            GameplayEvents.InteractionPromptChanged -= OnInteractionPrompt;
            GameplayEvents.MessageRequested -= OnMessage;
            GameplayEvents.UiRequested -= OnUiRequest;
            GameplayEvents.ObjectiveStateChanged -= OnObjectiveChanged;
            GameplayEvents.PlayerHealthChanged -= OnHealthChanged;
            GameplayEvents.PlayerStaminaChanged -= OnStaminaChanged;
            GameplayEvents.ItemPickedUp -= OnItemChanged;
            GameplayEvents.ItemDropped -= OnItemChanged;
            GameplayEvents.GameLoaded -= OnGameLoaded;
        }

        private void Start()
        {
            SetPanelActive(_inventoryPanel, false);
            SetPanelActive(_examinePanel, false);
            SetPanelActive(_computerPanel, false);
            SetPanelActive(_cctvPanel, false);
            SetPanelActive(_codePanel, false);
            SetPanelActive(_pausePanel, false);
            SetPanelActive(_gameOverPanel, false);
            if (_promptRoot != null)
                _promptRoot.SetActive(false);
            if (_messageText != null)
                _messageText.text = string.Empty;
        }

        private void Update()
        {
            UpdateVitals();
            UpdateObjectives();
            UpdateModal();

            if (_modal == GameplayPanel.None)
            {
                PlayerContext player = PlayerContext.Instance;
                if (player?.Input != null && player.Input.InputEnabled)
                {
                    if (player.Input.ConsumeInventoryPressed())
                        OpenInventory();
                    if (player.Input.ConsumePausePressed())
                        OpenPause();
                }
            }
            else if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (_modal != GameplayPanel.GameOver)
                    CloseModal();
            }
            else if (_modal == GameplayPanel.Computer && _terminal != null && _terminalInput != null &&
                     Keyboard.current != null)
            {
                if (Keyboard.current.upArrowKey.wasPressedThisFrame)
                    SetTerminalInput(_terminal.PreviousHistory());
                else if (Keyboard.current.downArrowKey.wasPressedThisFrame)
                    SetTerminalInput(_terminal.NextHistory());
            }

            if (Time.time > _messageUntil && _messageText != null && _messageText.text.Length > 0)
            {
                _messages.Clear();
                _messageText.text = string.Empty;
            }
        }

        private void UpdateVitals()
        {
            PlayerContext player = PlayerContext.Instance;
            if (player == null)
                return;

            float health = player.Health != null ? player.Health.CurrentHealth : 0f;
            float healthMax = player.Health != null ? player.Health.MaxHealth : 1f;
            if (_healthFill != null)
                _healthFill.fillAmount = Mathf.Clamp01(health / Mathf.Max(1f, healthMax));
            if (_healthText != null)
                _healthText.text = $"SALUD {health:F0}/{healthMax:F0}";

            float stamina = player.Stamina != null ? player.Stamina.Current : 0f;
            float staminaMax = player.Stamina != null ? player.Stamina.Max : 1f;
            if (_staminaFill != null)
                _staminaFill.fillAmount = Mathf.Clamp01(stamina / Mathf.Max(1f, staminaMax));
            if (_staminaText != null)
                _staminaText.text = $"RESISTENCIA {stamina:F0}/{staminaMax:F0}";

            if (_batteryText != null)
            {
                string battery = "BATERÍA --";
                if (player.Equipment != null && player.Equipment.SpawnedObject != null)
                {
                    PortableDevice device = player.Equipment.SpawnedObject.GetComponentInChildren<PortableDevice>();
                    if (device != null)
                        battery = $"{device.DeviceName.ToUpperInvariant()} {device.BatteryNormalized * 100f:F0}%";
                }
                _batteryText.text = battery;
            }

            if (_fearText != null)
            {
                FearSystem fear = player.GetComponent<FearSystem>();
                _fearText.text = fear != null ? $"TENSIÓN {fear.Fear:F0}%" : string.Empty;
            }
        }

        private void UpdateObjectives()
        {
            if (_objectivesText == null || Time.time < _nextObjectiveRefresh)
                return;
            _nextObjectiveRefresh = Time.time + 0.5f;

            ObjectiveManager manager = FindFirstObjectByType<ObjectiveManager>();
            if (manager == null)
            {
                _objectivesText.text = string.Empty;
                return;
            }

            StringBuilder builder = new StringBuilder();
            builder.AppendLine("OBJETIVOS");
            int shown = 0;
            for (int i = 0; i < manager.Objectives.Count && shown < 6; i++)
            {
                ObjectiveManager.RuntimeObjective objective = manager.Objectives[i];
                if (objective.definition == null)
                    continue;
                if (objective.state == ObjectiveState.Active)
                {
                    builder.AppendLine("• " + objective.definition.Title);
                    shown++;
                }
                else if (objective.state == ObjectiveState.Completed)
                {
                    builder.AppendLine("<color=#78d6a8>✓ " + objective.definition.Title + "</color>");
                    shown++;
                }
            }
            _objectivesText.text = builder.ToString();
        }

        private void UpdateModal()
        {
            if (_modal == GameplayPanel.Cctv && _monitor != null)
            {
                if (_cctvStatus != null)
                    _cctvStatus.text = _monitor.BuildStatus();
                if (_cctvFeed != null)
                {
                    SecurityCamera camera = _monitor.ActiveCamera;
                    _cctvFeed.texture = camera != null ? camera.FeedTexture : null;
                    _cctvFeed.enabled = camera != null && camera.HasSignal;
                }
            }

            if (_modal == GameplayPanel.Examine && _document != null)
            {
                if (_examineBody != null)
                    _examineBody.text = _document.CurrentPageText;
                if (_examineFooter != null)
                    _examineFooter.text = $"Página {_document.CurrentPage + 1}/{_document.PageCount}  ·  Zoom {_document.Zoom:F1}x";
            }
        }

        private void OnInteractionTarget(string name, bool hasTarget)
        {
            if (_promptRoot == null)
                return;
            _promptRoot.SetActive(hasTarget);
            if (!hasTarget)
                return;
            if (_promptName != null)
                _promptName.text = name;
        }

        private void OnInteractionPrompt(InteractionPrompt prompt)
        {
            if (_promptRoot == null)
                return;

            bool visible = !string.IsNullOrWhiteSpace(prompt.DisplayName) ||
                           !string.IsNullOrWhiteSpace(prompt.ActionLabel);
            _promptRoot.SetActive(visible);
            if (!visible)
                return;

            if (_promptName != null)
                _promptName.text = prompt.DisplayName;
            if (_promptAction != null)
            {
                if (!prompt.Enabled)
                    _promptAction.text = $"{prompt.ActionLabel}  ·  {prompt.DisabledReason}";
                else
                {
                    string secondary = prompt.HasSecondary ? $"    [X] {prompt.SecondaryLabel}" : string.Empty;
                    _promptAction.text = $"[{prompt.InputHint}] {prompt.ActionLabel}{secondary}";
                }
            }
        }

        private void OnMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return;

            _messages.Add(message);
            while (_messages.Count > 5)
                _messages.RemoveAt(0);
            if (_messageText != null)
                _messageText.text = string.Join("\n", _messages);
            _messageUntil = Time.time + 4f;
        }

        private void OnHealthChanged(float current, float max)
        {
            if (_healthText != null)
                _healthText.text = $"SALUD {current:F0}/{max:F0}";
        }

        private void OnStaminaChanged(float current, float max)
        {
            if (_staminaText != null)
                _staminaText.text = $"RESISTENCIA {current:F0}/{max:F0}";
        }

        private void OnObjectiveChanged(string id, ObjectiveState state)
        {
            _nextObjectiveRefresh = 0f;
        }

        private void OnItemChanged(ItemEvent evt)
        {
            if (_modal == GameplayPanel.Inventory)
                RebuildInventory();
        }

        private void OnGameLoaded()
        {
            _nextObjectiveRefresh = 0f;
        }

        private void OnUiRequest(UiRequest request)
        {
            if (_closing)
                return;

            switch (request.Panel)
            {
                case GameplayPanel.None:
                    if (_modal != GameplayPanel.None)
                        CloseModal();
                    break;
                case GameplayPanel.Inventory:
                    OpenInventory(request.Payload as StorageContainer);
                    break;
                case GameplayPanel.Examine:
                    OpenExamine(request);
                    break;
                case GameplayPanel.Computer:
                    OpenComputer(request.Payload as ComputerTerminal);
                    break;
                case GameplayPanel.Cctv:
                    OpenCctv(request.Payload as CameraMonitor);
                    break;
                case GameplayPanel.CodePanel:
                    OpenCode(request.Payload as CodeEntryRequest);
                    break;
                case GameplayPanel.Pause:
                    OpenPause();
                    break;
                case GameplayPanel.GameOver:
                    OpenGameOver(request.Title, request.Body);
                    break;
            }
        }

        private void OpenInventory(StorageContainer storage = null)
        {
            if (_modal == GameplayPanel.Inventory && storage == _storage)
                CloseModal();
            else
            {
                _storage = storage;
                ShowModal(GameplayPanel.Inventory, _inventoryPanel);
                RebuildInventory();
            }
        }

        private void OpenExamine(UiRequest request)
        {
            _document = request.Payload as ReadableDocument;
            _examination = request.Payload == null
                ? PlayerContext.Instance != null ? PlayerContext.Instance.GetComponent<ExaminationController>() : null
                : null;
            if (_examineTitle != null)
                _examineTitle.text = request.Title ?? "Objeto";
            if (_examineBody != null)
                _examineBody.text = request.Body ?? string.Empty;
            if (_examineFooter != null)
                _examineFooter.text = _document != null
                    ? $"Página {_document.CurrentPage + 1}/{_document.PageCount}"
                    : "Ratón: girar · Rueda: zoom · E/ESC: salir";
            ShowModal(GameplayPanel.Examine, _examinePanel);
        }

        private void OpenComputer(ComputerTerminal terminal)
        {
            _terminal = terminal;
            if (terminal == null)
                return;
            if (_terminalTitle != null)
                _terminalTitle.text = terminal.DisplayName;
            if (_terminalScreen != null)
                _terminalScreen.text = terminal.ScreenText;
            if (_terminalInput != null)
            {
                _terminalInput.text = string.Empty;
                _terminalInput.ActivateInputField();
                EventSystem.current?.SetSelectedGameObject(_terminalInput.gameObject);
            }
            ShowModal(GameplayPanel.Computer, _computerPanel);
        }

        private void OpenCctv(CameraMonitor monitor)
        {
            _monitor = monitor;
            if (monitor == null)
                return;
            if (_cctvStatus != null)
                _cctvStatus.text = monitor.BuildStatus();
            ShowModal(GameplayPanel.Cctv, _cctvPanel);
        }

        private void OpenCode(CodeEntryRequest request)
        {
            if (request == null || request.Lock == null)
                return;
            _codeRequest = request;
            if (_codeTitle != null)
                _codeTitle.text = request.Title ?? request.Lock.LockId;
            if (_codeBody != null)
                _codeBody.text = request.NumericOnly ? "Introduce el código numérico" : "Introduce la contraseña";
            if (_codeInput != null)
            {
                _codeInput.contentType = request.NumericOnly ? InputField.ContentType.IntegerNumber : InputField.ContentType.Standard;
                _codeInput.text = string.Empty;
                _codeInput.ActivateInputField();
                EventSystem.current?.SetSelectedGameObject(_codeInput.gameObject);
            }
            ShowModal(GameplayPanel.CodePanel, _codePanel);
        }

        private void OpenPause()
        {
            if (_modal == GameplayPanel.Pause)
            {
                CloseModal();
                return;
            }
            ShowModal(GameplayPanel.Pause, _pausePanel);
        }

        private void OpenGameOver(string title, string body)
        {
            Text[] texts = _gameOverPanel.GetComponentsInChildren<Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i].name == "Title")
                    texts[i].text = title ?? "Has caído";
                else if (texts[i].name == "Body")
                    texts[i].text = body ?? string.Empty;
            }
            ShowModal(GameplayPanel.GameOver, _gameOverPanel);
        }

        private void ShowModal(GameplayPanel panel, GameObject root)
        {
            if (_modal != GameplayPanel.None && _modal != panel)
                CloseModalInternal(notifyOwners: true);

            _modal = panel;
            SetPanelActive(_inventoryPanel, root == _inventoryPanel);
            SetPanelActive(_examinePanel, root == _examinePanel);
            SetPanelActive(_computerPanel, root == _computerPanel);
            SetPanelActive(_cctvPanel, root == _cctvPanel);
            SetPanelActive(_codePanel, root == _codePanel);
            SetPanelActive(_pausePanel, root == _pausePanel);
            SetPanelActive(_gameOverPanel, root == _gameOverPanel);

            PlayerContext player = PlayerContext.Instance;
            if (player != null && panel != GameplayPanel.GameOver)
            {
                player.LockMovement("UI");
                player.SetCursorLocked(false);
            }
            if (player != null && panel == GameplayPanel.Pause)
            {
                player.Input?.SetControlLock("Paused", true);
            }

            Time.timeScale = panel == GameplayPanel.Pause ? 0f : 1f;
        }

        private void CloseModal()
        {
            if (_modal == GameplayPanel.None || _closing)
                return;
            _closing = true;
            GameplayPanel previous = _modal;
            _modal = GameplayPanel.None;
            SetPanelActive(_inventoryPanel, false);
            SetPanelActive(_examinePanel, false);
            SetPanelActive(_computerPanel, false);
            SetPanelActive(_cctvPanel, false);
            SetPanelActive(_codePanel, false);
            SetPanelActive(_pausePanel, false);
            SetPanelActive(_gameOverPanel, false);
            Time.timeScale = 1f;

            ReadableDocument document = _document;
            ComputerTerminal terminal = _terminal;
            CameraMonitor monitor = _monitor;
            ExaminationController examination = _examination;
            _document = null;
            _terminal = null;
            _monitor = null;
            _examination = null;
            _codeRequest = null;
            _storage = null;

            PlayerContext player = PlayerContext.Instance;
            if (player != null)
            {
                player.UnlockMovement("UI");
                player.Input?.SetControlLock("Paused", false);
                if (player.Health == null || !player.Health.IsDead)
                    player.SetCursorLocked(true);
            }

            if (previous == GameplayPanel.Examine && examination != null)
                examination.End();
            else if (previous == GameplayPanel.Examine && document != null)
                document.Close();
            else if (previous == GameplayPanel.Computer && terminal != null)
                terminal.CloseSession();
            else if (previous == GameplayPanel.Cctv && monitor != null)
                monitor.CloseSession();

            _closing = false;
        }

        private void CloseModalInternal(bool notifyOwners)
        {
            _closing = true;
            _modal = GameplayPanel.None;
            SetPanelActive(_inventoryPanel, false);
            SetPanelActive(_examinePanel, false);
            SetPanelActive(_computerPanel, false);
            SetPanelActive(_cctvPanel, false);
            SetPanelActive(_codePanel, false);
            SetPanelActive(_pausePanel, false);
            Time.timeScale = 1f;
            _closing = false;
        }

        private void RebuildInventory()
        {
            if (_inventoryList == null)
                return;

            for (int i = _inventoryList.childCount - 1; i >= 0; i--)
                Destroy(_inventoryList.GetChild(i).gameObject);

            PlayerContext player = PlayerContext.Instance;
            Inventory inventory = player?.Inventory;

            if (_inventoryTitle != null)
                _inventoryTitle.text = _storage != null
                    ? _storage.ContainerName
                    : "INVENTARIO";

            float y = 0f;
            if (_storage != null)
            {
                y = AddLabel(_inventoryList, "CONTENEDOR", y, MutedColor);
                for (int i = 0; i < _storage.Contents.Count; i++)
                {
                    StoredItem stored = _storage.Contents[i];
                    ItemDefinition definition = ItemDefinition.Find(stored.itemId);
                    string label = (definition != null ? definition.DisplayName : stored.itemId) + " x" + stored.quantity;
                    int index = i;
                    y = AddRow(_inventoryList, label, y, "Tomar", () =>
                    {
                        if (_storage.TryWithdrawToInventory(inventory, index))
                            RebuildInventory();
                    });
                }
                y += 8f;
            }

            if (inventory != null)
            {
                y = AddLabel(_inventoryList, _storage != null ? "JUGADOR" : "OBJETOS", y, MutedColor);
                if (inventory.Items.Count == 0)
                    y = AddLabel(_inventoryList, "(vacío)", y, MutedColor);

                for (int i = 0; i < inventory.Items.Count; i++)
                {
                    ItemInstance item = inventory.Items[i];
                    if (item.Definition == null)
                        continue;
                    string label = $"{item.DisplayName} x{item.Quantity} [{item.Definition.Category}]";
                    ItemInstance captured = item;

                    if (_storage != null)
                    {
                        y = AddRow(_inventoryList, label, y, "Guardar", () =>
                        {
                            if (_storage.TryDepositFromInventory(inventory, captured))
                                RebuildInventory();
                        });
                    }
                    else
                    {
                        y = AddRow(_inventoryList, label, y, "Equipar", () =>
                        {
                            player?.Equipment?.Equip(captured);
                            CloseModal();
                        }, "Soltar", () =>
                        {
                            inventory.Drop(captured, player?.Camera != null ? player.Camera.transform : null);
                            RebuildInventory();
                        }, "Examinar", () =>
                        {
                            if (captured.Definition.CanExamine)
                            {
                                if (_examination == null)
                                    _examination = player != null ? player.GetComponent<ExaminationController>() : null;
                                if (_examination != null)
                                {
                                    _examination.Begin(captured.Definition, null);
                                    OpenExamine(new UiRequest(GameplayPanel.Examine,
                                        captured.DisplayName, captured.Definition.Description, null));
                                }
                            }
                        });
                    }
                }
            }

            // "Combine" helper: select two items using the first two entries.
            if (_storage == null && inventory != null && inventory.Items.Count >= 2)
            {
                y += 10f;
                AddRow(_inventoryList, "Combinar los dos primeros objetos", y, "Combinar", () =>
                {
                    ItemCombiner combiner = player != null ? player.GetComponent<ItemCombiner>() : null;
                    if (combiner == null && player != null)
                        combiner = player.gameObject.AddComponent<ItemCombiner>();
                    if (combiner != null)
                        combiner.TryCombine(inventory.Items[0], inventory.Items[1], out _);
                    RebuildInventory();
                });
            }

            RectTransform content = _inventoryList;
            content.sizeDelta = new Vector2(content.sizeDelta.x, Mathf.Max(0f, y));
        }

        private float AddLabel(RectTransform parent, string text, float y, Color color)
        {
            GameObject label = new GameObject("Label", typeof(RectTransform), typeof(Text));
            label.transform.SetParent(parent, false);
            RectTransform rect = label.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -y);
            rect.sizeDelta = new Vector2(0f, 26f);
            Text component = label.GetComponent<Text>();
            component.font = _font;
            component.fontSize = fontSize - 2;
            component.color = color;
            component.text = text;
            return y + 28f;
        }

        private float AddRow(RectTransform parent, string label, float y, string action1, Action callback1,
            string action2 = null, Action callback2 = null, string action3 = null, Action callback3 = null)
        {
            GameObject row = new GameObject("Row", typeof(RectTransform));
            row.transform.SetParent(parent, false);
            RectTransform rect = row.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -y);
            rect.sizeDelta = new Vector2(0f, 38f);

            GameObject labelObject = new GameObject("Text", typeof(RectTransform), typeof(Text));
            labelObject.transform.SetParent(row.transform, false);
            RectTransform labelRect = labelObject.GetComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(0.56f, 1f);
            labelRect.offsetMin = new Vector2(8f, 2f);
            labelRect.offsetMax = new Vector2(-4f, -2f);
            Text labelText = labelObject.GetComponent<Text>();
            labelText.font = _font;
            labelText.fontSize = fontSize - 2;
            labelText.color = Color.white;
            labelText.alignment = TextAnchor.MiddleLeft;
            labelText.text = label;

            float x = 0.57f;
            if (!string.IsNullOrEmpty(action1))
                CreateRowButton(row.transform, action1, callback1, ref x);
            if (!string.IsNullOrEmpty(action2))
                CreateRowButton(row.transform, action2, callback2, ref x);
            if (!string.IsNullOrEmpty(action3))
                CreateRowButton(row.transform, action3, callback3, ref x);

            return y + 42f;
        }

        private void CreateRowButton(Transform parent, string label, Action callback, ref float anchorX)
        {
            const float width = 0.13f;
            Button button = CreateButton(parent, label, callback, fontSize - 4);
            RectTransform rect = button.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(anchorX, 0.12f);
            rect.anchorMax = new Vector2(anchorX + width, 0.88f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            anchorX += width + 0.012f;
        }

        private void SubmitTerminal()
        {
            if (_terminal == null || _terminalInput == null)
                return;
            string result = _terminal.SubmitCommand(_terminalInput.text);
            _terminalInput.text = string.Empty;
            if (_terminalScreen != null)
                _terminalScreen.text = result;
            if (_terminal == null || !_terminal.IsSessionOpen)
            {
                CloseModal();
                return;
            }
            _terminalInput.ActivateInputField();
            EventSystem.current?.SetSelectedGameObject(_terminalInput.gameObject);
        }

        private void RunTerminalCommand(string command)
        {
            if (_terminal == null)
                return;
            string result = _terminal.SubmitCommand(command);
            if (_terminalScreen != null)
                _terminalScreen.text = result;
            if (_terminal == null || !_terminal.IsSessionOpen)
            {
                CloseModal();
                return;
            }
            if (_terminalInput != null)
            {
                _terminalInput.text = string.Empty;
                _terminalInput.ActivateInputField();
                EventSystem.current?.SetSelectedGameObject(_terminalInput.gameObject);
            }
        }

        private void SetTerminalInput(string text)
        {
            if (_terminalInput == null)
                return;
            _terminalInput.text = text ?? string.Empty;
            _terminalInput.caretPosition = _terminalInput.text.Length;
            _terminalInput.ActivateInputField();
            EventSystem.current?.SetSelectedGameObject(_terminalInput.gameObject);
        }

        private void SubmitCode()
        {
            if (_codeRequest?.Lock == null || _codeInput == null)
                return;

            string attempt = _codeInput.text;
            if (_codeRequest.Door != null)
            {
                if (_codeRequest.Door.SubmitCode(attempt))
                    CloseModal();
                else
                    _codeInput.text = string.Empty;
                return;
            }

            if (!_codeRequest.Lock.TryUnlockWithPassword(attempt, out string reason))
            {
                if (_codeBody != null)
                    _codeBody.text = reason;
                _codeInput.text = string.Empty;
                _codeInput.ActivateInputField();
                return;
            }

            _codeRequest.OnSuccess?.Invoke(attempt);
            CloseModal();
        }

        private void ToggleInventory()
        {
            if (_modal == GameplayPanel.Inventory)
                CloseModal();
            else
                OpenInventory();
        }

        private void BuildUi()
        {
            _font = LoadFont();
            EnsureEventSystem();

            GameObject canvasObject = new GameObject("GameplayCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            _canvas = canvasObject.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _hudRoot = CreateRect("HUD", _canvas.transform).gameObject;
            Stretch(_hudRoot.GetComponent<RectTransform>());

            BuildVitals();
            BuildPrompt();
            BuildMessages();
            BuildObjectives();
            BuildPanels();
        }

        private void BuildVitals()
        {
            GameObject vitals = CreatePanel(_hudRoot.transform, "Vitals", new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -178f), new Vector2(360f, -24f), new Color(0f, 0f, 0f, 0.45f));
            _vitalsRoot = vitals;
            _healthText = CreateText(vitals.transform, "HealthText", "SALUD", fontSize - 2, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(12f, -30f), new Vector2(-12f, -6f));
            _myBar(vitals.transform, out _healthFill, -36f, new Color(0.85f, 0.25f, 0.22f));
            _staminaText = CreateText(vitals.transform, "StaminaText", "RESISTENCIA", fontSize - 2, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(12f, -76f), new Vector2(-12f, -52f));
            _myBar(vitals.transform, out _staminaFill, -82f, new Color(0.3f, 0.75f, 0.95f));
            _batteryText = CreateText(vitals.transform, "BatteryText", "BATERÍA --", fontSize - 4, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(12f, -118f), new Vector2(-12f, -94f));
            _fearText = CreateText(vitals.transform, "FearText", "TENSIÓN 0%", fontSize - 4, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(12f, -146f), new Vector2(-12f, -122f));
            _vitalsRoot.SetActive(showVitalsPanel);
        }

        public void SetVitalsVisible(bool visible)
        {
            showVitalsPanel = visible;
            if (_vitalsRoot != null)
                _vitalsRoot.SetActive(visible);
        }

        private void _myBar(Transform parent, out Image fill, float topOffset, Color color)
        {
            GameObject background = CreatePanel(parent, "Bar", new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(12f, topOffset - 12f), new Vector2(-12f, topOffset), new Color(0.1f, 0.1f, 0.1f, 0.9f));
            RectTransform backgroundRect = background.GetComponent<RectTransform>();
            GameObject fillObject = CreateRect("Fill", backgroundRect);
            RectTransform fillRect = fillObject.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            fill = fillObject.AddComponent<Image>();
            fill.color = color;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 1f;
        }

        private void BuildPrompt()
        {
            _promptRoot = CreatePanel(_hudRoot.transform, "Prompt", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-260f, 40f), new Vector2(260f, 118f), new Color(0.02f, 0.03f, 0.04f, 0.82f));
            _promptName = CreateText(_promptRoot.transform, "Name", "", fontSize, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(10f, 0f), new Vector2(-10f, -6f));
            _promptAction = CreateText(_promptRoot.transform, "Action", "", fontSize - 2, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0.5f), new Vector2(10f, 6f), new Vector2(-10f, 0f));
            _promptAction.color = AccentColor;
        }

        private void BuildMessages()
        {
            _messageText = CreateText(_hudRoot.transform, "Messages", string.Empty, fontSize - 2, TextAnchor.LowerLeft,
                new Vector2(0f, 0f), new Vector2(0.42f, 0f), new Vector2(28f, 24f), new Vector2(0f, 170f));
            _messageText.color = new Color(0.88f, 0.9f, 0.92f, 0.95f);
        }

        private void BuildObjectives()
        {
            GameObject panel = CreatePanel(_hudRoot.transform, "ObjectivesPanel", new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-444f, -300f), new Vector2(-24f, -24f), new Color(0f, 0f, 0f, 0.35f));
            _objectivesText = CreateText(panel.transform, "Objectives", string.Empty, fontSize - 3, TextAnchor.UpperLeft,
                Vector2.zero, Vector2.one, new Vector2(12f, 10f), new Vector2(-12f, -10f));
            _objectivesText.color = MutedColor;
        }

        private void BuildPanels()
        {
            // Inventory / container
            _inventoryPanel = CreatePanel(_hudRoot.transform, "InventoryPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-340f, -320f), new Vector2(340f, 320f), PanelColor);
            _inventoryTitle = CreateText(_inventoryPanel.transform, "Title", "INVENTARIO", fontSize + 2, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -44f), new Vector2(-100f, -10f));
            CreateButton(_inventoryPanel.transform, "Cerrar", CloseModal, fontSize - 3,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-100f, -42f), new Vector2(-12f, -10f));
            GameObject scrollContent = CreateRect("List", _inventoryPanel.transform).gameObject;
            RectTransform listRect = scrollContent.GetComponent<RectTransform>();
            listRect.anchorMin = new Vector2(0f, 0f);
            listRect.anchorMax = new Vector2(1f, 1f);
            listRect.offsetMin = new Vector2(18f, 18f);
            listRect.offsetMax = new Vector2(-18f, -52f);
            _inventoryList = listRect;

            // Examine/document
            _examinePanel = CreatePanel(_hudRoot.transform, "ExaminePanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-380f, -300f), new Vector2(380f, 300f), PanelColor);
            _examineTitle = CreateText(_examinePanel.transform, "Title", "Objeto", fontSize + 2, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(22f, -48f), new Vector2(-120f, -12f));
            _examineBody = CreateText(_examinePanel.transform, "Body", string.Empty, fontSize - 1, TextAnchor.UpperLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(22f, 76f), new Vector2(-22f, -56f));
            _examineFooter = CreateText(_examinePanel.transform, "Footer", string.Empty, fontSize - 3, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0.6f, 0f), new Vector2(22f, 18f), new Vector2(-10f, 70f));
            _examineFooter.color = MutedColor;
            CreateButton(_examinePanel.transform, "Anterior", () => _document?.PreviousPage(), fontSize - 4,
                new Vector2(0.6f, 0f), new Vector2(0.72f, 0f), new Vector2(0f, 18f), new Vector2(-4f, 62f));
            CreateButton(_examinePanel.transform, "Siguiente", () => _document?.NextPage(), fontSize - 4,
                new Vector2(0.72f, 0f), new Vector2(0.84f, 0f), new Vector2(4f, 18f), new Vector2(-4f, 62f));
            CreateButton(_examinePanel.transform, "Cerrar", CloseModal, fontSize - 3,
                new Vector2(0.84f, 0f), new Vector2(1f, 0f), new Vector2(4f, 18f), new Vector2(-18f, 62f));

            // Computer
            _computerPanel = CreatePanel(_hudRoot.transform, "ComputerPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-440f, -340f), new Vector2(440f, 340f), new Color(0.01f, 0.03f, 0.02f, 0.97f));
            _terminalTitle = CreateText(_computerPanel.transform, "Title", "TERMINAL", fontSize + 2, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -46f), new Vector2(-120f, -12f));
            _terminalTitle.color = AccentColor;
            CreateButton(_computerPanel.transform, "Cerrar", CloseModal, fontSize - 3,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-100f, -42f), new Vector2(-12f, -10f));
            CreateButton(_computerPanel.transform, "INICIO", () => RunTerminalCommand("main"), fontSize - 4,
                new Vector2(0.02f, 1f), new Vector2(0.17f, 1f), new Vector2(0f, -92f), new Vector2(0f, -58f));
            CreateButton(_computerPanel.transform, "TERMINAL", () => RunTerminalCommand("help"), fontSize - 4,
                new Vector2(0.18f, 1f), new Vector2(0.34f, 1f), new Vector2(0f, -92f), new Vector2(0f, -58f));
            CreateButton(_computerPanel.transform, "REGISTROS", () => RunTerminalCommand("records"), fontSize - 4,
                new Vector2(0.35f, 1f), new Vector2(0.53f, 1f), new Vector2(0f, -92f), new Vector2(0f, -58f));
            CreateButton(_computerPanel.transform, "ARCHIVOS", () => RunTerminalCommand("files"), fontSize - 4,
                new Vector2(0.54f, 1f), new Vector2(0.71f, 1f), new Vector2(0f, -92f), new Vector2(0f, -58f));
            CreateButton(_computerPanel.transform, "ESTADO", () => RunTerminalCommand("status"), fontSize - 4,
                new Vector2(0.72f, 1f), new Vector2(0.86f, 1f), new Vector2(0f, -92f), new Vector2(0f, -58f));
            _terminalScreen = CreateText(_computerPanel.transform, "Screen", string.Empty, fontSize - 2, TextAnchor.UpperLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(24f, 82f), new Vector2(-24f, -104f));
            _terminalScreen.color = new Color(0.55f, 0.95f, 0.7f);
            _terminalInput = CreateInputField(_computerPanel.transform, "CommandInput", "Escribe un comando...",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(24f, 18f), new Vector2(-120f, 68f));
            _terminalInput.onEndEdit.AddListener(_ => SubmitTerminal());
            CreateButton(_computerPanel.transform, "Enviar", SubmitTerminal, fontSize - 3,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-110f, 18f), new Vector2(-12f, 68f));

            // CCTV
            _cctvPanel = CreatePanel(_hudRoot.transform, "CctvPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-500f, -320f), new Vector2(500f, 320f), PanelColor);
            Text title = CreateText(_cctvPanel.transform, "Title", "MONITOR DE VIGILANCIA", fontSize + 2, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(22f, -44f), new Vector2(-120f, -10f));
            title.color = AccentColor;
            _cctvStatus = CreateText(_cctvPanel.transform, "Status", string.Empty, fontSize - 2, TextAnchor.UpperLeft,
                new Vector2(0f, 0.35f), new Vector2(0.36f, 1f), new Vector2(22f, 0f), new Vector2(-10f, -56f));
            _cctvStatus.color = MutedColor;

            GameObject feed = new GameObject("Feed", typeof(RectTransform), typeof(RawImage));
            feed.transform.SetParent(_cctvPanel.transform, false);
            RectTransform feedRect = feed.GetComponent<RectTransform>();
            feedRect.anchorMin = new Vector2(0.38f, 0.12f);
            feedRect.anchorMax = new Vector2(0.98f, 0.9f);
            feedRect.offsetMin = Vector2.zero;
            feedRect.offsetMax = Vector2.zero;
            _cctvFeed = feed.GetComponent<RawImage>();
            _cctvFeed.color = Color.white;

            CreateButton(_cctvPanel.transform, "◀ Anterior", () => _monitor?.PreviousCamera(), fontSize - 4,
                new Vector2(0f, 0f), new Vector2(0.18f, 0f), new Vector2(22f, 18f), new Vector2(-4f, 62f));
            CreateButton(_cctvPanel.transform, "Siguiente ▶", () => _monitor?.NextCamera(), fontSize - 4,
                new Vector2(0.18f, 0f), new Vector2(0.36f, 0f), new Vector2(4f, 18f), new Vector2(-4f, 62f));
            CreateButton(_cctvPanel.transform, "Registros", ShowCctvRecords, fontSize - 4,
                new Vector2(0.56f, 0f), new Vector2(0.72f, 0f), new Vector2(4f, 18f), new Vector2(-4f, 62f));
            CreateButton(_cctvPanel.transform, "Cerrar", CloseModal, fontSize - 3,
                new Vector2(0.86f, 0f), new Vector2(1f, 0f), new Vector2(4f, 18f), new Vector2(-18f, 62f));

            // Code panel
            _codePanel = CreatePanel(_hudRoot.transform, "CodePanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-220f, -160f), new Vector2(220f, 160f), PanelColor);
            _codeTitle = CreateText(_codePanel.transform, "Title", "CÓDIGO", fontSize + 2, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -42f), new Vector2(-20f, -10f));
            _codeBody = CreateText(_codePanel.transform, "Body", "", fontSize - 2, TextAnchor.UpperLeft,
                new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(20f, 0f), new Vector2(-20f, -48f));
            _codeInput = CreateInputField(_codePanel.transform, "CodeInput", "····",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(20f, 74f), new Vector2(-20f, 122f));
            _codeInput.onEndEdit.AddListener(_ => SubmitCode());
            CreateButton(_codePanel.transform, "Confirmar", SubmitCode, fontSize - 3,
                new Vector2(0f, 0f), new Vector2(0.48f, 0f), new Vector2(20f, 18f), new Vector2(-6f, 62f));
            CreateButton(_codePanel.transform, "Cerrar", CloseModal, fontSize - 3,
                new Vector2(0.52f, 0f), new Vector2(1f, 0f), new Vector2(6f, 18f), new Vector2(-20f, 62f));

            // Pause
            _pausePanel = CreatePanel(_hudRoot.transform, "PausePanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-220f, -250f), new Vector2(220f, 250f), PanelColor);
            Text pauseTitle = CreateText(_pausePanel.transform, "Title", "PAUSA", fontSize + 4, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(10f, -64f), new Vector2(-10f, -14f));
            pauseTitle.color = AccentColor;
            CreateButton(_pausePanel.transform, "Reanudar", CloseModal, fontSize - 2,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(30f, -116f), new Vector2(-30f, -74f));
            CreateButton(_pausePanel.transform, "Guardar partida", () => SaveManager.Save(0), fontSize - 2,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(30f, -172f), new Vector2(-30f, -130f));
            CreateButton(_pausePanel.transform, "Cargar partida", () => SaveManager.Load(0), fontSize - 2,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(30f, -228f), new Vector2(-30f, -186f));
            CreateButton(_pausePanel.transform, "Punto de control", () => SaveManager.SaveCheckpoint(99), fontSize - 2,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(30f, -284f), new Vector2(-30f, -242f));
            CreateButton(_pausePanel.transform, "Salir", Application.Quit, fontSize - 2,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(30f, -340f), new Vector2(-30f, -298f));

            // Game over
            _gameOverPanel = CreatePanel(_hudRoot.transform, "GameOverPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-320f, -180f), new Vector2(320f, 180f), new Color(0.08f, 0.02f, 0.02f, 0.96f));
            Text gameOverTitle = CreateText(_gameOverPanel.transform, "Title", "SISTEMA VITAL COMPROMETIDO",
                fontSize + 2, TextAnchor.MiddleCenter, new Vector2(0f, 0.55f), new Vector2(1f, 1f),
                new Vector2(20f, 0f), new Vector2(-20f, -20f));
            gameOverTitle.color = DangerColor;
            CreateText(_gameOverPanel.transform, "Body", string.Empty, fontSize - 2, TextAnchor.UpperCenter,
                new Vector2(0f, 0.3f), new Vector2(1f, 0.58f), new Vector2(24f, 0f), new Vector2(-24f, 0f));
            CreateButton(_gameOverPanel.transform, "Reintentar", Respawn, fontSize - 2,
                new Vector2(0.05f, 0.06f), new Vector2(0.47f, 0.25f), Vector2.zero, Vector2.zero);
            CreateButton(_gameOverPanel.transform, "Cargar checkpoint", LoadCheckpoint, fontSize - 2,
                new Vector2(0.53f, 0.06f), new Vector2(0.95f, 0.25f), Vector2.zero, Vector2.zero);
        }

        private void ShowCctvRecords()
        {
            if (_monitor == null || _cctvStatus == null)
                return;
            List<CctvRecord> records = _monitor.QueryRecords();
            StringBuilder builder = new StringBuilder();
            builder.AppendLine(_monitor.BuildStatus());
            builder.AppendLine("REGISTROS: " + records.Count);
            int start = Mathf.Max(0, records.Count - 6);
            for (int i = start; i < records.Count; i++)
                builder.AppendLine(records[i].timestampUtc + "  " + records[i].reason);
            _cctvStatus.text = builder.ToString();
        }

        private void Respawn()
        {
            PlayerContext player = PlayerContext.Instance;
            PlayerHealth health = player != null ? player.Health : null;
            CloseModal();
            player?.Input?.SetControlLock("Paused", false);
            if (health != null)
                health.Revive(0f);
        }

        private void LoadCheckpoint()
        {
            SaveManager.LoadCheckpoint(99);
            PlayerContext player = PlayerContext.Instance;
            if (player?.Health != null && player.Health.IsDead)
                player.Health.Revive(0f);
            CloseModal();
        }

        private void EnsureEventSystem()
        {
            EventSystem existing = FindFirstObjectByType<EventSystem>();
            if (existing != null)
                return;
            GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem));
            InputSystemUIInputModule module = eventSystem.AddComponent<InputSystemUIInputModule>();
            // The project input asset only defines gameplay actions, so install the
            // package's default UI actions to keep mouse/keyboard navigation working.
            module.AssignDefaultActions();
        }

        private Font LoadFont()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (font == null)
                font = Font.CreateDynamicFontFromOSFont("Arial", 16);
            return font;
        }

        private GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            GameObject panel = new GameObject(name, typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(parent, false);
            RectTransform rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            Image image = panel.GetComponent<Image>();
            image.color = color;
            return panel;
        }

        private static GameObject CreateRect(string name, Transform parent)
        {
            GameObject gameObject = new GameObject(name, typeof(RectTransform));
            gameObject.transform.SetParent(parent, false);
            return gameObject;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private Text CreateText(Transform parent, string name, string text, int size, TextAnchor alignment,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color? color = null)
        {
            GameObject gameObject = new GameObject(name, typeof(RectTransform), typeof(Text));
            gameObject.transform.SetParent(parent, false);
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            Text component = gameObject.GetComponent<Text>();
            component.font = _font;
            component.fontSize = Mathf.Max(8, size);
            component.alignment = alignment;
            component.color = color ?? Color.white;
            component.text = text;
            component.horizontalOverflow = HorizontalWrapMode.Wrap;
            component.verticalOverflow = VerticalWrapMode.Overflow;
            component.supportRichText = true;
            return component;
        }

        private Button CreateButton(Transform parent, string label, Action callback, int size,
            Vector2? anchorMin = null, Vector2? anchorMax = null, Vector2? offsetMin = null, Vector2? offsetMax = null)
        {
            GameObject gameObject = new GameObject("Button_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
            gameObject.transform.SetParent(parent, false);
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin ?? new Vector2(0f, 0f);
            rect.anchorMax = anchorMax ?? new Vector2(1f, 0f);
            rect.offsetMin = offsetMin ?? new Vector2(0f, 0f);
            rect.offsetMax = offsetMax ?? new Vector2(0f, 40f);

            Image image = gameObject.GetComponent<Image>();
            image.color = ButtonColor;
            Button button = gameObject.GetComponent<Button>();
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(0.28f, 0.36f, 0.42f);
            colors.pressedColor = AccentColor;
            button.colors = colors;
            button.onClick.AddListener(() => callback?.Invoke());

            Text text = CreateText(gameObject.transform, "Label", label, size, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, 0f));
            text.raycastTarget = false;
            return button;
        }

        private InputField CreateInputField(Transform parent, string name, string placeholder,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            GameObject gameObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(InputField));
            gameObject.transform.SetParent(parent, false);
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;

            Image image = gameObject.GetComponent<Image>();
            image.color = new Color(0.02f, 0.03f, 0.04f, 1f);

            InputField input = gameObject.GetComponent<InputField>();
            Text textComponent = CreateText(gameObject.transform, "Text", string.Empty, fontSize - 2,
                TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(10f, 2f), new Vector2(-10f, -2f));
            textComponent.raycastTarget = false;
            Text placeholderComponent = CreateText(gameObject.transform, "Placeholder", placeholder, fontSize - 2,
                TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(10f, 2f), new Vector2(-10f, -2f),
                new Color(0.55f, 0.58f, 0.6f, 0.65f));
            placeholderComponent.raycastTarget = false;
            input.textComponent = textComponent;
            input.placeholder = placeholderComponent;
            input.targetGraphic = image;
            input.lineType = InputField.LineType.SingleLine;
            return input;
        }

        private static void SetPanelActive(GameObject panel, bool active)
        {
            if (panel != null)
                panel.SetActive(active);
        }
    }
}
