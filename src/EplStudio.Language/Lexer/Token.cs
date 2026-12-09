namespace EplStudio.Language.Lexer;

/// <summary>词法单元：种类 + 原文 + 行列号（1 起）。</summary>
public readonly record struct Token(TokenKind Kind, string Text, int Line, int Col);
