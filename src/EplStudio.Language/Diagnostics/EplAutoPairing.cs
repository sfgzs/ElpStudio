namespace EplStudio.Language.Diagnostics;

public static class EplAutoPairing
{
    public static char? GetClosingCharacter(char openingCharacter, char? nextCharacter, bool isCodePosition)
    {
        if (!isCodePosition)
            return null;

        char? closingCharacter = openingCharacter switch
        {
            '(' => ')',
            '{' => '}',
            '"' => '"',
            _ => null,
        };

        return closingCharacter == nextCharacter ? null : closingCharacter;
    }
}
