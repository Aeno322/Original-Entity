using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Interactive computer/terminal. Owns credentials, power dependency, a virtual
    /// file system and configurable commands; the UI only forwards text and renders
    /// the resulting lines. Commands are resolved by <see cref="CommandProcessor"/>
    /// so new commands can be registered without touching this class.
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
        private readonly List<string> _history = new List<string>(32);
        private readonly List<string> _eventLog = new List<string>(64);
        private CommandProcessor _commands;
        private RecordsManager _records;
        private DocumentManager _documents;
        private UniqueId _uniqueId;
        private bool _sessionOpen;
        private PlayerContext _currentPlayer;
        private int _historyCursor;

        public string DisplayName => displayName;
        public TerminalKind Kind => kind;
        public string Prompt => prompt;
        public bool IsPowered => powered;
        public bool IsLocked => locked;
        public bool IsSessionOpen => _sessionOpen;
        public VirtualFileSystem FileSystem => fileSystem;
        public string ScreenText => _screen.ToString();
        public int PermissionLevel => permissionLevel;
        public IReadOnlyList<string> History => _history;
        public string TerminalId => string.IsNullOrWhiteSpace(terminalId)
            ? (_uniqueId != null ? _uniqueId.Id : name)
            : terminalId;
        public string SaveId => "terminal:" + TerminalId;

        private void Awake()
        {
            _uniqueId = GetComponent<UniqueId>();
            if (fileSystem == null)
                fileSystem = new VirtualFileSystem();
            _records = new RecordsManager(fileSystem);
            _documents = new DocumentManager(fileSystem);
            fileSystem.SetAccessLevel(locked ? 0 : permissionLevel);
            BuildCommands();
            WriteLine("Sistema iniciado. Escribe 'help' para ver los comandos.");
            Log("Inicio de terminal");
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

            Log("Sesión abierta");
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
            Log("Sesión cerrada");
            GameplayEvents.RequestUi(GameplayPanel.None);
        }

        public void ClearScreen()
        {
            _screen.Clear();
        }

        /// <summary>
        /// Executes one command line. Input is trimmed and matched case-insensitively;
        /// unknown verbs return a visible error instead of failing silently.
        /// </summary>
        public string SubmitCommand(string raw)
        {
            if (!_sessionOpen)
                return _screen.ToString();

            string command = (raw ?? string.Empty).Trim();
            if (command.Length == 0)
                return _screen.ToString();

            WriteLine(prompt + command);
            _history.Add(command);
            if (_history.Count > 60)
                _history.RemoveAt(0);
            _historyCursor = _history.Count;

            string[] parts = command.Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
            string verb = parts[0].ToLowerInvariant();
            string argument = parts.Length > 1 ? parts[1].Trim() : string.Empty;

            if (!_commands.TryExecute(this, verb, argument, out TerminalCommandResult result))
            {
                WriteLine("Comando desconocido: " + verb + ". Escribe 'help'.");
                Log("Comando desconocido: " + verb);
                return _screen.ToString();
            }

            if (result.ClearScreen)
                _screen.Clear();
            if (!string.IsNullOrEmpty(result.Output))
                WriteLine(result.Output.TrimEnd());
            if (result.CloseSession)
                CloseSession();

            return _screen.ToString();
        }

        public string PreviousHistory()
        {
            if (_history.Count == 0)
                return string.Empty;
            _historyCursor = Mathf.Max(0, _historyCursor - 1);
            return _history[_historyCursor];
        }

        public string NextHistory()
        {
            if (_history.Count == 0)
                return string.Empty;
            _historyCursor = Mathf.Min(_history.Count, _historyCursor + 1);
            return _historyCursor >= _history.Count ? string.Empty : _history[_historyCursor];
        }

        private void BuildCommands()
        {
            _commands = new CommandProcessor();
            _commands.Register("help", "Muestra la lista de comandos", "HELP",
                (t, a) => TerminalCommandResult.Text(BuildHelpText()));
            _commands.Register("status", "Estado del sistema y de la sesión", "STATUS",
                (t, a) => TerminalCommandResult.Text(BuildStatusText()));
            _commands.Register("records", "Lista los registros disponibles", "RECORDS",
                (t, a) => TerminalCommandResult.Text(BuildRecordsText()));
            _commands.Register("logs", "Historial de actividad de la terminal", "LOGS",
                (t, a) => TerminalCommandResult.Text(BuildLogsText()));
            _commands.Register("date", "Fecha y hora del sistema", "DATE",
                (t, a) => TerminalCommandResult.Text(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")));
            _commands.Register("clear", "Limpia la pantalla", "CLEAR",
                (t, a) => TerminalCommandResult.Clear);
            _commands.Register("exit", "Cierra la sesión de la terminal", "EXIT",
                (t, a) => TerminalCommandResult.Close);

            _commands.Register("ls", "Lista archivos del directorio actual", "LS [ruta]",
                (t, a) => { ListFiles(a); return TerminalCommandResult.Text(string.Empty); });
            _commands.Register("dir", "Alias de LS", "DIR [ruta]",
                (t, a) => { ListFiles(a); return TerminalCommandResult.Text(string.Empty); });
            _commands.Register("files", "Muestra el índice de archivos", "FILES",
                (t, a) => { ListFiles(a); return TerminalCommandResult.Text(string.Empty); });
            _commands.Register("cat", "Lee un archivo o registro", "CAT <id|nombre>",
                (t, a) => { ReadFile(a, false); return TerminalCommandResult.Text(string.Empty); });
            _commands.Register("open", "Alias de CAT", "OPEN <id|nombre>",
                (t, a) => { ReadFile(a, false); return TerminalCommandResult.Text(string.Empty); });
            _commands.Register("read", "Lee un registro con formato de ficha", "READ <id>",
                (t, a) => { ReadFile(a, true); return TerminalCommandResult.Text(string.Empty); });
            _commands.Register("login", "Desbloquea la sesión", "LOGIN <clave>",
                (t, a) => { TryLogin(a); return TerminalCommandResult.Text(string.Empty); });
            _commands.Register("unlock", "Alias de LOGIN", "UNLOCK <clave>",
                (t, a) => { TryLogin(a); return TerminalCommandResult.Text(string.Empty); });
            _commands.Register("delete", "Elimina un archivo desbloqueado", "DELETE <archivo>",
                (t, a) => { DeleteFile(a); return TerminalCommandResult.Text(string.Empty); });
            _commands.Register("rm", "Alias de DELETE", "RM <archivo>",
                (t, a) => { DeleteFile(a); return TerminalCommandResult.Text(string.Empty); });
            _commands.Register("history", "Comandos ejecutados en esta sesión", "HISTORY",
                (t, a) => TerminalCommandResult.Text(BuildHistoryText()));
            _commands.Register("whoami", "Nivel de acceso de la sesión", "WHOAMI",
                (t, a) => TerminalCommandResult.Text("Usuario de sesión. Nivel de acceso: " + fileSystem.AccessLevel));
            _commands.Register("pwd", "Directorio actual", "PWD",
                (t, a) => TerminalCommandResult.Text("/"));
            _commands.Register("main", "Pantalla principal de la terminal", "MAIN",
                (t, a) => { ClearScreen(); return TerminalCommandResult.Text(BuildHeader() + "\n\n" + BuildStatusText()); });

            for (int i = 0; i < customCommands.Count; i++)
            {
                TerminalCustomCommand custom = customCommands[i];
                if (custom == null || string.IsNullOrWhiteSpace(custom.name))
                    continue;
                TerminalCustomCommand captured = custom;
                _commands.Register(captured.name, captured.description, captured.name, (t, a) =>
                {
                    if (captured.requiresUnlocked && locked)
                        return TerminalCommandResult.Text("Acceso denegado.");
                    string line = string.IsNullOrWhiteSpace(a) ? captured.output : captured.output + " " + a;
                    return TerminalCommandResult.Text(line);
                });
            }
        }

        private string BuildHelpText()
        {
            StringBuilder builder = new StringBuilder(_commands.BuildHelp());
            builder.AppendLine();
            builder.AppendLine("La entrada no distingue mayúsculas y acepta espacios sobrantes.");
            builder.AppendLine("Usa RECORDS y READ <id> para consultar registros; EXIT para salir.");
            return builder.ToString();
        }

        private string BuildStatusText()
        {
            int records = _records != null ? _records.Records.Count : 0;
            int documents = _documents != null ? _documents.Documents.Count : 0;
            return "ESTADO DEL SISTEMA\n" +
                   "Equipo: " + displayName + "\n" +
                   "ID: " + TerminalId + "\n" +
                   "Energía: " + (powered ? "OK" : "SIN SUMINISTRO") + "\n" +
                   "Sesión: " + (_sessionOpen ? "ABIERTA" : "CERRADA") + "\n" +
                   "Bloqueo: " + (locked ? "ACTIVO" : "LIBRE") + "\n" +
                   "Nivel de acceso: " + fileSystem.AccessLevel + "/5\n" +
                   "Registros: " + records + " · Documentos: " + documents + "\n" +
                   "Fecha: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        }

        private string BuildRecordsText()
        {
            return _records != null ? _records.BuildCatalog() : "(sin registros)";
        }

        private string BuildLogsText()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("REGISTRO DE ACTIVIDAD");
            if (_eventLog.Count == 0)
                builder.AppendLine("(sin eventos)");
            for (int i = _eventLog.Count - 1; i >= 0; i--)
                builder.AppendLine("• " + _eventLog[i]);
            builder.AppendLine();
            builder.AppendLine("HISTORIAL DE COMANDOS");
            if (_history.Count == 0)
                builder.AppendLine("(sin comandos)");
            for (int i = 0; i < _history.Count; i++)
                builder.AppendLine("  " + (i + 1) + ". " + _history[i]);
            return builder.ToString();
        }

        private string BuildHistoryText()
        {
            if (_history.Count == 0)
                return "(sin comandos)";
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < _history.Count; i++)
                builder.AppendLine((i + 1) + ". " + _history[i]);
            return builder.ToString();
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
                Log("Sesión desbloqueada");
                GameplayEvents.RaiseLockState(TerminalId, false);
            }
            else
            {
                WriteLine("Acceso denegado.");
                Log("Intento de acceso fallido");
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
                string status = file.locked ? " [BLOQUEADO]" : file.isAvailable ? string.Empty : " [NO DISPONIBLE]";
                WriteLine((file.isFolder ? "[DIR] " : "[FILE] ") + file.name +
                          (string.IsNullOrWhiteSpace(file.date) ? string.Empty : "  " + file.date) + status);
            }
        }

        private void ReadFile(string name, bool formatted)
        {
            if (locked)
            {
                WriteLine("Sesión bloqueada.");
                return;
            }
            if (string.IsNullOrWhiteSpace(name))
            {
                WriteLine("Uso: read <id|nombre>");
                return;
            }

            VirtualFile file = fileSystem.Find(name);
            if (file == null || file.isFolder)
            {
                WriteLine("Archivo no encontrado: " + name);
                return;
            }
            if (!file.isAvailable)
            {
                WriteLine("Registro no disponible: " + file.DisplayTitle);
                return;
            }

            if (formatted)
            {
                WriteLine("╔════════════════════════════════════════");
                WriteLine("║ " + file.DisplayTitle);
                WriteLine("║ Categoría: " + file.category + " · Fecha: " + file.date);
                WriteLine("║ ID: " + (string.IsNullOrWhiteSpace(file.id) ? file.name : file.id));
                WriteLine("╚════════════════════════════════════════");
            }

            fileSystem.TryRead(file.name, out string content);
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

        private void Log(string entry)
        {
            if (string.IsNullOrWhiteSpace(entry))
                return;
            _eventLog.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + entry);
            if (_eventLog.Count > 80)
                _eventLog.RemoveAt(0);
        }

        private string BuildHeader()
        {
            return (locked ? "SESIÓN BLOQUEADA" : "SESIÓN ACTIVA") +
                   " · " + displayName + " · Nivel " + fileSystem.AccessLevel;
        }

        private void WriteLine(string line)
        {
            _screen.AppendLine(line ?? string.Empty);
            if (_screen.Length > 10000)
                _screen.Remove(0, _screen.Length - 8000);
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
            Log(powered ? "Suministro restablecido" : "Pérdida de suministro");
            if (!powered && _sessionOpen)
            {
                WriteLine("--- PÉRDIDA DE SUMINISTRO ---");
                CloseSession();
            }
            GameplayEvents.RaiseDevicePower(TerminalId, powered);
        }

        /// <summary>Allows scenes without a PowerManager to use the terminal.</summary>
        public void SetRequiresPower(bool value) => requiresPower = value;

        /// <summary>Sets the circuit id used by section level power change events.</summary>
        public void SetCircuitId(string value)
        {
            if (!string.IsNullOrWhiteSpace(value))
                circuitId = value;
        }

        public void Configure(VirtualFileSystem system, string id, bool startLocked, string pass)
        {
            fileSystem = system ?? new VirtualFileSystem();
            terminalId = id;
            locked = startLocked;
            password = pass ?? string.Empty;
            _records = new RecordsManager(fileSystem);
            _documents = new DocumentManager(fileSystem);
            fileSystem.SetAccessLevel(startLocked ? 0 : permissionLevel);
            BuildCommands();
        }

        /// <summary>Runtime wiring used by the level bootstrapper.</summary>
        public void ConfigureForLevel(string id, VirtualFileSystem system,
            bool startLocked = false, string pass = null, string label = null)
        {
            Configure(system, id, startLocked, pass);
            if (!string.IsNullOrWhiteSpace(label))
                displayName = label;
            Log("Terminal configurada");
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
