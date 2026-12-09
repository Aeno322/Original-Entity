using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Interactive computer/terminal. Owns credentials, power dependency, a virtual
    /// file system and configurable commands; the UI only forwards text and renders
    /// the resulting lines.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ComputerTerminal : MonoBehaviour, IInteractable, ISaveable
    {
        [Header("Identity")]
        [SerializeField] private string terminalId;
        [SerializeField] private string displayName = "Terminal";
        [SerializeField] private TerminalKind kind = TerminalKind.Computer;
        [SerializeField] private string prompt = "> ";

        [Header("Access")]
        [SerializeField] private bool locked;
        [SerializeField] private string password = "1234";
        [SerializeField, Min(0)] private int permissionLevel = 1;

        [Header("Power")]
        [SerializeField] private string circuitId = "main";
        [SerializeField] private bool requiresPower = true;
        [SerializeField] private bool powered;

        [Header("Files")]
        [SerializeField] private VirtualFileSystem fileSystem = new VirtualFileSystem();

        [Header("Commands")]
        [SerializeField] private List<TerminalCustomCommand> customCommands = new List<TerminalCustomCommand>();

        private readonly StringBuilder _screen = new StringBuilder(1024);
        private UniqueId _uniqueId;
        private bool _sessionOpen;
        private PlayerContext _currentPlayer;

        public string DisplayName => displayName;
        public TerminalKind Kind => kind;
        public string Prompt => prompt;
        public bool IsPowered => powered;
        public bool IsLocked => locked;
        public bool IsSessionOpen => _sessionOpen;
        public VirtualFileSystem FileSystem => fileSystem;
        public string ScreenText => _screen.ToString();
        public int PermissionLevel => permissionLevel;
        public string TerminalId => string.IsNullOrWhiteSpace(terminalId)
            ? (_uniqueId != null ? _uniqueId.Id : name)
            : terminalId;
        public string SaveId => "terminal:" + TerminalId;

        private void Awake()
        {
            _uniqueId = GetComponent<UniqueId>();
            if (fileSystem == null)
                fileSystem = new VirtualFileSystem();
            fileSystem.SetAccessLevel(locked ? 0 : permissionLevel);
            WriteLine("Sistema iniciado. Escribe 'help' para ver los comandos.");
        }

        private void OnEnable()
        {
            SaveManager.Register(this);
            GameplayEvents.CircuitPowerChanged += OnCircuitPowerChanged;
        }

        private void OnDisable()
        {
            SaveManager.Unregister(this);
            GameplayEvents.CircuitPowerChanged -= OnCircuitPowerChanged;
            if (_sessionOpen)
                CloseSession();
        }

        private void Start()
        {
            if (requiresPower && PowerManager.Instance != null)
                SetPowered(PowerManager.Instance.IsCircuitPowered(circuitId));
            else
                SetPowered(!requiresPower);
        }

        public bool CanInteract(InteractionContext context) => true;

        public IReadOnlyList<InteractionAction> GetActions(InteractionContext context)
        {
            return new[]
            {
                new InteractionAction(InteractionType.Use,
                    _sessionOpen ? "Cerrar terminal" : "Usar terminal", "E",
                    powered, powered ? null : "Sin energía")
            };
        }

        public bool Interact(InteractionContext context, InteractionType type)
        {
            if (!powered)
            {
                GameplayEvents.Message("La terminal no tiene energía");
                GameplayEvents.RaiseAccessDenied(TerminalId, "Sin energía");
                return false;
            }

            if (_sessionOpen)
            {
                CloseSession();
                return true;
            }

            OpenSession(context);
            return true;
        }

        public void OpenSession(InteractionContext context)
        {
            if (!powered || _sessionOpen)
                return;

            _sessionOpen = true;
            _currentPlayer = PlayerContext.Instance;
            if (_currentPlayer != null)
            {
                _currentPlayer.LockMovement("UI");
                _currentPlayer.SetCursorLocked(false);
            }

            GameplayEvents.RequestUi(GameplayPanel.Computer, displayName, BuildHeader(), this);
        }

        public void CloseSession()
        {
            if (!_sessionOpen)
                return;
            _sessionOpen = false;
            if (_currentPlayer != null)
            {
                _currentPlayer.UnlockMovement("UI");
                _currentPlayer.SetCursorLocked(true);
                _currentPlayer = null;
            }
            GameplayEvents.RequestUi(GameplayPanel.None);
        }

        public void ClearScreen()
        {
            _screen.Clear();
        }

        public string SubmitCommand(string raw)
        {
            if (!_sessionOpen)
                return string.Empty;

            string command = (raw ?? string.Empty).Trim();
            WriteLine(prompt + command);
            if (command.Length == 0)
                return command;

            string[] parts = command.Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
            string verb = parts[0].ToLowerInvariant();
            string argument = parts.Length > 1 ? parts[1].Trim() : string.Empty;

            switch (verb)
            {
                case "help":
                    WriteHelp();
                    break;
                case "clear":
                    _screen.Clear();
                    break;
                case "login":
                case "unlock":
                    TryLogin(argument);
                    break;
                case "ls":
                case "dir":
                    ListFiles(argument);
                    break;
                case "cat":
                case "open":
                    ReadFile(argument);
                    break;
                case "delete":
                case "rm":
                    DeleteFile(argument);
                    break;
                case "status":
                    WriteLine(fileSystem.CanRead(null) ? "Permisos insuficientes" : "Permisos: " + fileSystem.AccessLevel);
                    WriteLine("Energía: " + (powered ? "OK" : "SIN SUMINISTRO"));
                    break;
                default:
                    if (!TryCustomCommand(verb, argument))
                        WriteLine("Comando desconocido: " + verb);
                    break;
            }

            return _screen.ToString();
        }

        private void TryLogin(string attempt)
        {
            if (!locked)
            {
                WriteLine("Sesión ya desbloqueada.");
                return;
            }

            if (string.Equals(attempt, password, StringComparison.Ordinal))
            {
                locked = false;
                fileSystem.SetAccessLevel(permissionLevel);
                WriteLine("Acceso concedido. Nivel " + permissionLevel + ".");
                GameplayEvents.RaiseLockState(TerminalId, false);
            }
            else
            {
                WriteLine("Acceso denegado.");
                GameplayEvents.RaiseAccessDenied(TerminalId, "Credenciales incorrectas");
            }
        }

        private void ListFiles(string path)
        {
            if (locked)
            {
                WriteLine("Sesión bloqueada. Usa 'login <contraseña>'.");
                return;
            }

            List<VirtualFile> files = fileSystem.List(string.IsNullOrWhiteSpace(path) ? "/" : path);
            if (files.Count == 0)
            {
                WriteLine("(sin archivos)");
                return;
            }

            for (int i = 0; i < files.Count; i++)
            {
                VirtualFile file = files[i];
                WriteLine((file.isFolder ? "[DIR] " : "[FILE] ") + file.name + (file.locked ? " [BLOQUEADO]" : ""));
            }
        }

        private void ReadFile(string name)
        {
            if (locked)
            {
                WriteLine("Sesión bloqueada.");
                return;
            }
            if (string.IsNullOrWhiteSpace(name))
            {
                WriteLine("Uso: cat <archivo>");
                return;
            }

            fileSystem.TryRead(name, out string content);
            WriteLine(content);
        }

        private void DeleteFile(string name)
        {
            if (locked)
            {
                WriteLine("Sesión bloqueada.");
                return;
            }
            WriteLine(fileSystem.Delete(name) ? "Archivo eliminado." : "No se pudo eliminar.");
        }

        private bool TryCustomCommand(string verb, string argument)
        {
            for (int i = 0; i < customCommands.Count; i++)
            {
                TerminalCustomCommand custom = customCommands[i];
                if (custom == null || !string.Equals(custom.name, verb, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (custom.requiresUnlocked && locked)
                {
                    WriteLine("Acceso denegado.");
                    return true;
                }
                WriteLine(string.IsNullOrWhiteSpace(argument) ? custom.output : custom.output + " " + argument);
                return true;
            }
            return false;
        }

        private void WriteHelp()
        {
            WriteLine("Comandos: help, ls, cat <archivo>, login <clave>, delete <archivo>, status, clear");
            for (int i = 0; i < customCommands.Count; i++)
            {
                if (customCommands[i] != null)
                    WriteLine("  " + customCommands[i].name + " - " + customCommands[i].description);
            }
        }

        private string BuildHeader()
        {
            return locked ? "SESIÓN BLOQUEADA" : "SESIÓN ACTIVA";
        }

        private void WriteLine(string line)
        {
            if (string.IsNullOrEmpty(line))
                _screen.AppendLine();
            else
                _screen.AppendLine(line);
            if (_screen.Length > 8000)
                _screen.Remove(0, _screen.Length - 6000);
        }

        private void OnCircuitPowerChanged(string changedCircuit, bool hasPower)
        {
            if (changedCircuit == circuitId)
                SetPowered(hasPower);
        }

        public void SetPowered(bool value)
        {
            if (powered == value)
                return;
            powered = value;
            if (!powered && _sessionOpen)
            {
                WriteLine("--- PÉRDIDA DE SUMINISTRO ---");
                CloseSession();
            }
            GameplayEvents.RaiseDevicePower(TerminalId, powered);
        }

        public void Configure(VirtualFileSystem system, string id, bool startLocked, string pass)
        {
            fileSystem = system ?? new VirtualFileSystem();
            terminalId = id;
            locked = startLocked;
            password = pass ?? string.Empty;
            fileSystem.SetAccessLevel(startLocked ? 0 : permissionLevel);
        }

        public string CaptureState()
        {
            return JsonUtility.ToJson(new State
            {
                locked = locked,
                fileSystemJson = fileSystem.SerializeToJson()
            });
        }

        public void RestoreState(string json)
        {
            State state = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<State>(json);
            if (state == null)
                return;
            locked = state.locked;
            if (!string.IsNullOrWhiteSpace(state.fileSystemJson))
                fileSystem.DeserializeFromJson(state.fileSystemJson);
            fileSystem.SetAccessLevel(locked ? 0 : permissionLevel);
        }

        [Serializable]
        private sealed class State
        {
            public bool locked;
            public string fileSystemJson;
        }
    }

    public enum TerminalKind
    {
        Computer,
        Terminal,
        Server
    }

}
