using System;
using System.Collections.Generic;
using System.Text;

namespace Bodycam.Gameplay
{
    /// <summary>Outcome of a terminal command, kept independent from any UI.</summary>
    public sealed class TerminalCommandResult
    {
        public string Output = string.Empty;
        public bool ClearScreen;
        public bool CloseSession;

        public static TerminalCommandResult Text(string output) => new TerminalCommandResult { Output = output ?? string.Empty };
        public static readonly TerminalCommandResult Clear = new TerminalCommandResult { ClearScreen = true };
        public static readonly TerminalCommandResult Close = new TerminalCommandResult { CloseSession = true };
    }

    public sealed class TerminalCommand
    {
        public string Name;
        public string Description;
        public string Usage;
        public Func<ComputerTerminal, string, TerminalCommandResult> Handler;
    }

    /// <summary>
    /// Modular terminal command registry. Commands are registered by name and can
    /// be added at runtime without touching the terminal core.
    /// </summary>
    public sealed class CommandProcessor
    {
        private readonly Dictionary<string, TerminalCommand> _commands =
            new Dictionary<string, TerminalCommand>(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyCollection<TerminalCommand> Commands => _commands.Values;

        public void Register(string name, string description, string usage,
            Func<ComputerTerminal, string, TerminalCommandResult> handler)
        {
            if (string.IsNullOrWhiteSpace(name) || handler == null)
                return;

            _commands[name.Trim()] = new TerminalCommand
            {
                Name = name.Trim(),
                Description = description ?? string.Empty,
                Usage = usage ?? string.Empty,
                Handler = handler
            };
        }

        public void Register(TerminalCommand command)
        {
            if (command == null || string.IsNullOrWhiteSpace(command.Name) || command.Handler == null)
                return;
            _commands[command.Name.Trim()] = command;
        }

        public bool TryExecute(ComputerTerminal terminal, string verb, string argument,
            out TerminalCommandResult result)
        {
            result = null;
            if (string.IsNullOrWhiteSpace(verb))
                return false;
            if (!_commands.TryGetValue(verb.Trim(), out TerminalCommand command))
                return false;

            result = command.Handler(terminal, argument ?? string.Empty) ?? TerminalCommandResult.Text(string.Empty);
            return true;
        }

        public string BuildHelp()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Comandos disponibles:");
            foreach (TerminalCommand command in _commands.Values)
            {
                string usage = string.IsNullOrWhiteSpace(command.Usage) ? command.Name : command.Usage;
                builder.AppendLine("  " + usage.PadRight(16) + " " + command.Description);
            }
            return builder.ToString();
        }
    }
}
