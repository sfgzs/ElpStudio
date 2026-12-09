using EplStudio.Language.Compiler;

namespace EplStudio.App;

internal sealed class DesignerUndoHistory
{
    private const int MaximumHistoryEntries = 100;
    private readonly Dictionary<FormDefinition, FormHistory> _histories = new();

    public bool CanUndo(FormDefinition form) => GetHistory(form).Undo.Count > 0;

    public bool CanRedo(FormDefinition form) => GetHistory(form).Redo.Count > 0;

    public void Record(FormDefinition form, string snapshot)
    {
        FormHistory history = GetHistory(form);
        if (history.Undo.Count == 0 || !string.Equals(history.Undo.Peek(), snapshot, StringComparison.Ordinal))
            Push(history.Undo, snapshot);
        history.Redo.Clear();
    }

    public void Commit(FormDefinition form, string before, string after)
    {
        if (string.Equals(before, after, StringComparison.Ordinal)) return;

        FormHistory history = GetHistory(form);
        if (history.Undo.Count == 0 || !string.Equals(history.Undo.Peek(), before, StringComparison.Ordinal))
            Push(history.Undo, before);
        history.Redo.Clear();
    }

    public string? Undo(FormDefinition form, string current)
    {
        FormHistory history = GetHistory(form);
        if (history.Undo.Count == 0) return null;

        string previous = history.Undo.Pop();
        Push(history.Redo, current);
        return previous;
    }

    public string? Redo(FormDefinition form, string current)
    {
        FormHistory history = GetHistory(form);
        if (history.Redo.Count == 0) return null;

        string next = history.Redo.Pop();
        Push(history.Undo, current);
        return next;
    }

    public void Clear() => _histories.Clear();

    private FormHistory GetHistory(FormDefinition form)
    {
        if (!_histories.TryGetValue(form, out FormHistory? history))
        {
            history = new FormHistory();
            _histories.Add(form, history);
        }
        return history;
    }

    private static void Push(Stack<string> history, string snapshot)
    {
        history.Push(snapshot);
        if (history.Count <= MaximumHistoryEntries) return;
        string[] retained = history.Take(MaximumHistoryEntries).Reverse().ToArray();
        history.Clear();
        foreach (string entry in retained) history.Push(entry);
    }

    private sealed class FormHistory
    {
        public Stack<string> Undo { get; } = new();
        public Stack<string> Redo { get; } = new();
    }
}
