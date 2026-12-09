namespace EplStudio.Language.Lexer;

/// <summary>词法单元种类。关键字经 <see cref="Keywords.Map"/> 映射入此枚举。</summary>
public enum TokenKind
{
    Identifier,
    Number,
    String,
    Character,
    // 关键字
    Var,          // 变量
    StaticVar,    // 静态变量
    ArrayVar,     // 数组变量
    Const,        // 常量
    Func,         // 子程序
    Return,       // 返回
    If,           // 如果
    Else,         // 否则
    While,        // 循环（当条件成立时）
    Do,           // 执行（先执行后判断）
    For,          // C循环
    ForEach,      // 遍历
    In,           // in / 在
    Break,        // 跳出
    Continue,     // 继续
    Try,          // 尝试
    Catch,        // 捕获
    Finally,      // 最后
    Throw,        // 抛出
    Switch,       // 假如
    Case,         // 为
    Default,      // 为其他
    Class,        // 类
    Struct,       // 结构体
    Interface,    // 接口
    Enum,         // 枚举
    Null,         // 空值
    Public,       // 公开
    Protected,    // 扩展
    Private,      // 私有
    Static,       // 静态
    Create,       // 创建
    True,         // 真
    False,        // 假
    BuiltinPrint, // 输出
    BuiltinInput, // 输入
    BuiltinControlText, // 控件文本
    BuiltinSetControlText, // 设置控件文本
    BuiltinMessageBox, // 信息框
    BuiltinAskQuestion, // 弹出询问（是/否，返回逻辑）
    BuiltinAskConfirm, // 弹出确认（确定/取消，返回逻辑）
    BuiltinShowWarning, // 弹出警告
    BuiltinShowError, // 弹出错误
    BuiltinShowInfo, // 弹出提示
    BuiltinShowForm, // 显示窗体
    BuiltinHideForm, // 隐藏窗体
    BuiltinCloseForm, // 关闭窗体
    BuiltinReadBoolTag,
    BuiltinReadInt16Tag,
    BuiltinWriteBoolTag,
    BuiltinWriteInt16Tag,
    BuiltinApiCall,
    // 运算符
    Assign,       // =
    PlusAssign,   // +=
    MinusAssign,  // -=
    StarAssign,   // *=
    SlashAssign,  // /=
    PercentAssign,// %=
    AndAssign,    // &=
    OrAssign,     // |=
    XorAssign,    // ^=
    LeftShiftAssign,  // <<=
    RightShiftAssign, // >>=
    Plus,         // +
    Minus,        // -
    Star,         // *
    Slash,        // /
    Percent,      // %
    Eq,           // ==
    Ne,           // !=
    Lt,           // <
    Le,           // <=
    Gt,           // >
    Ge,           // >=
    LeftShift,    // <<
    RightShift,   // >>
    AndAnd,       // &&
    Ampersand,    // &
    OrOr,         // ||
    Pipe,         // |
    Caret,        // ^
    Tilde,        // ~
    Question,     // ?
    QuestionDot,  // ?.
    Is,           // is
    As,           // as
    Not,          // !
    Increment,    // ++
    Decrement,    // --
    // 界符
    LParen,       // (
    RParen,       // )
    LBracket,     // [
    RBracket,     // ]
    Dot,          // .
    Colon,        // :
    LBrace,       // {
    RBrace,       // }
    Semicolon,    // ;
    Comma,        // ,
    // 扩展：字符串字面量形态与空合并运算符（追加在末尾，避免改变既有枚举值）
    InterpolatedString,          // $"..."
    VerbatimString,              // @"..."
    InterpolatedVerbatimString,  // $@"..." / @$"..."
    RawString,                   // """..."""
    InterpolatedRawString,       // $"""..."""
    QuestionQuestion,            // ??
    Eof,
}
