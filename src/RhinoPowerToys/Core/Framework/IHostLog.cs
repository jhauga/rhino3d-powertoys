namespace RhinoPowerToys.Core.Framework
{
  /// <summary>
  /// Where the host prints. The Rhino implementation writes to the command line and puts
  /// <see cref="LogPrefix.Text"/> in front of every line.
  /// </summary>
  public interface IHostLog
  {
    void WriteLine(string message);
  }

  /// <summary>What a module prints with. Every line gets the Power Toys prefix.</summary>
  public interface IModuleLog
  {
    void Info(string message);
  }

  /// <summary>The prefix every printed line starts with.</summary>
  public static class LogPrefix
  {
    public const string Text = "Power Toys: ";

    /// <summary>The message with the prefix in front, never doubled.</summary>
    public static string Apply(string message)
    {
      message = message ?? string.Empty;
      return message.StartsWith(Text, System.StringComparison.Ordinal) ? message : Text + message;
    }
  }
}
