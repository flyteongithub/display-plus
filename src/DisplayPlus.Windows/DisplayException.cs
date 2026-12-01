namespace DisplayPlus.Windows;

/// <summary>A display API call failed. The code is the Win32 error.</summary>
public sealed class DisplayException(string message, int code) : Exception($"{message} (error {code})")
{
    public int Code { get; } = code;
}
