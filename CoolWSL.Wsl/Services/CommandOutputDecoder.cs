using System.Text;

namespace CoolWSL.Wsl.Services;

public static class CommandOutputDecoder
{
    /// <summary>
    /// Decodes redirected process output. wsl.exe writes UTF-16LE unless it honours WSL_UTF8=1, and commands run
    /// inside a distro write UTF-8, so the encoding is detected: UTF-16LE when the bytes start with its BOM or have
    /// NUL bytes at odd positions after ASCII characters, otherwise UTF-8.
    /// </summary>
    public static string Decode(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);

        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        }

        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        }

        for (var index = 1; index < bytes.Length; index += 2)
        {
            if (bytes[index] == 0 && bytes[index - 1] is > 0 and < 0x80)
            {
                return Encoding.Unicode.GetString(bytes);
            }
        }

        return Encoding.UTF8.GetString(bytes);
    }
}
