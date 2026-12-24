namespace Aviora.Core.Input;

/// <summary>
/// Describes a candidate text edit evaluated by <see cref="ITextInputFilter"/> and <see cref="TextInputFilterEngine"/>.
/// </summary>
public readonly struct TextInputEditContext
{
    /// <summary>Initializes a new edit context.</summary>
    /// <param name="currentText">The existing text before the edit.</param>
    /// <param name="proposedText">The candidate text after applying the edit.</param>
    /// <param name="selectionStart">The starting selection index prior to the edit.</param>
    /// <param name="selectionLength">The replaced selection length prior to the edit.</param>
    /// <param name="proposedCaretIndex">The expected caret index in <paramref name="proposedText"/>.</param>
    /// <param name="isPaste">Whether the edit originated from a paste or bulk text replacement.</param>
    public TextInputEditContext(
        string currentText,
        string proposedText,
        int selectionStart,
        int selectionLength,
        int proposedCaretIndex,
        bool isPaste = false)
    {
        CurrentText = currentText ?? string.Empty;
        ProposedText = proposedText ?? string.Empty;
        SelectionStart = selectionStart < 0 ? 0 : selectionStart;
        SelectionLength = selectionLength < 0 ? 0 : selectionLength;
        ProposedCaretIndex = proposedCaretIndex < 0
            ? 0
            : (proposedCaretIndex > ProposedText.Length ? ProposedText.Length : proposedCaretIndex);
        IsPaste = isPaste;
    }

    /// <summary>Gets the existing text before the edit.</summary>
    public string CurrentText { get; }

    /// <summary>Gets the candidate full text after the edit.</summary>
    public string ProposedText { get; }

    /// <summary>Gets the starting selection index before the edit.</summary>
    public int SelectionStart { get; }

    /// <summary>Gets the selection length replaced by the edit.</summary>
    public int SelectionLength { get; }

    /// <summary>Gets the candidate caret index inside <see cref="ProposedText"/>.</summary>
    public int ProposedCaretIndex { get; }

    /// <summary>Gets whether the edit came from pasting or bulk text assignment.</summary>
    public bool IsPaste { get; }
}

/// <summary>
/// Represents the sanitized text and caret position produced by <see cref="TextInputFilterEngine"/>
/// or an <see cref="ITextInputFilter"/>.
/// </summary>
public readonly struct TextInputFilterResult
{
    /// <summary>Initializes a new filter result.</summary>
    /// <param name="text">The accepted text.</param>
    /// <param name="caretIndex">The adjusted caret index inside <paramref name="text"/>.</param>
    /// <param name="wasModified">Whether the proposed text was rejected or transformed.</param>
    public TextInputFilterResult(string text, int caretIndex, bool wasModified)
    {
        Text = text ?? string.Empty;
        CaretIndex = caretIndex < 0 ? 0 : (caretIndex > Text.Length ? Text.Length : caretIndex);
        WasModified = wasModified;
    }

    /// <summary>Gets the accepted text.</summary>
    public string Text { get; }

    /// <summary>Gets the caret position mapped into <see cref="Text"/>.</summary>
    public int CaretIndex { get; }

    /// <summary>Gets whether the candidate input was modified or rejected.</summary>
    public bool WasModified { get; }
}

/// <summary>
/// Defines a custom, AOT-safe text filtering and commit-time normalization strategy.
/// </summary>
public interface ITextInputFilter
{
    /// <summary>Evaluates a candidate text edit and returns the accepted text and caret position.</summary>
    TextInputFilterResult FilterEdit(in TextInputEditContext context);

    /// <summary>Normalizes or coerces the text when the user commits the input.</summary>
    string CoerceCommit(string text);
}
