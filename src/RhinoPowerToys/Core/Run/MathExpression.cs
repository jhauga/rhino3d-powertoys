using System;
using System.Collections.Generic;
using System.Globalization;

namespace RhinoPowerToys.Core.Run
{
  /// <summary>The result of evaluating an expression.</summary>
  public readonly struct MathResult
  {
    MathResult(bool ok, double value, string error)
    {
      Ok = ok;
      Value = value;
      Error = error ?? string.Empty;
    }

    public bool Ok { get; }

    public double Value { get; }

    public string Error { get; }

    /// <summary>The value as Rhino Run shows and copies it: invariant culture, up to 15 significant digits.</summary>
    public string Text => Ok ? Format(Value) : string.Empty;

    public static MathResult Success(double value) => new MathResult(true, value, null);

    public static MathResult Failure(string error) => new MathResult(false, double.NaN, error);

    public static string Format(double value)
    {
      if (double.IsNaN(value) || double.IsInfinity(value))
        return value.ToString(CultureInfo.InvariantCulture);
      var rounded = Math.Round(value, 12);
      if (rounded == 0)
        rounded = 0;
      return rounded.ToString("G15", CultureInfo.InvariantCulture);
    }
  }

  /// <summary>
  /// Rhino Run's calculator, for "=" queries. Numbers use a decimal point in any culture.
  /// Operators + - * / ^ % (modulo), parentheses and unary minus; ^ binds tighter than unary
  /// minus and groups to the right, so -2^2 is -4 and 2^3^2 is 512. Constants pi and e.
  /// Functions sqrt abs round floor ceil min max sin cos tan asin acos atan log (base 10)
  /// ln exp. Angles are in radians, as in Rhino's own command-line calculator.
  /// </summary>
  public sealed class MathExpression
  {
    readonly string text;
    int pos;

    MathExpression(string text)
    {
      this.text = text;
    }

    public static MathResult Evaluate(string expression)
    {
      if (string.IsNullOrWhiteSpace(expression))
        return MathResult.Failure("Type an expression after =, such as =2*(3+4).");
      try
      {
        var parser = new MathExpression(expression);
        double value = parser.ParseSum();
        parser.SkipSpaces();
        if (parser.pos < parser.text.Length)
          throw new FormatException("Unexpected \"" + parser.text.Substring(parser.pos, 1) + "\" at position " + (parser.pos + 1) + ".");
        if (double.IsNaN(value))
          return MathResult.Failure("The result is not a number.");
        if (double.IsInfinity(value))
          return MathResult.Failure("The result is too large, or a division by zero.");
        return MathResult.Success(value);
      }
      catch (FormatException ex)
      {
        return MathResult.Failure(ex.Message);
      }
    }

    void SkipSpaces()
    {
      while (pos < text.Length && char.IsWhiteSpace(text[pos]))
        pos++;
    }

    bool Take(char c)
    {
      SkipSpaces();
      if (pos < text.Length && text[pos] == c)
      {
        pos++;
        return true;
      }
      return false;
    }

    double ParseSum()
    {
      double value = ParseProduct();
      while (true)
      {
        if (Take('+'))
          value += ParseProduct();
        else if (Take('-'))
          value -= ParseProduct();
        else
          return value;
      }
    }

    double ParseProduct()
    {
      double value = ParseUnary();
      while (true)
      {
        if (Take('*'))
          value *= ParseUnary();
        else if (Take('/'))
          value /= ParseUnary();
        else if (Take('%'))
        {
          double divisor = ParseUnary();
          value = value - divisor * Math.Floor(value / divisor);
        }
        else
          return value;
      }
    }

    double ParseUnary()
    {
      if (Take('-'))
        return -ParseUnary();
      if (Take('+'))
        return ParseUnary();
      return ParsePower();
    }

    double ParsePower()
    {
      double value = ParseAtom();
      if (Take('^'))
        return Math.Pow(value, ParseUnary());
      return value;
    }

    double ParseAtom()
    {
      SkipSpaces();
      if (pos >= text.Length)
        throw new FormatException("The expression ends too early.");
      if (Take('('))
      {
        double inner = ParseSum();
        if (!Take(')'))
          throw new FormatException("A \")\" is missing.");
        return inner;
      }
      char c = text[pos];
      if (char.IsDigit(c) || c == '.')
        return ParseNumber();
      if (char.IsLetter(c))
        return ParseName();
      throw new FormatException("Unexpected \"" + c + "\" at position " + (pos + 1) + ".");
    }

    double ParseNumber()
    {
      int start = pos;
      while (pos < text.Length && (char.IsDigit(text[pos]) || text[pos] == '.'))
        pos++;
      if (pos < text.Length && (text[pos] == 'e' || text[pos] == 'E')
          && pos + 1 < text.Length && (char.IsDigit(text[pos + 1]) || ((text[pos + 1] == '-' || text[pos + 1] == '+') && pos + 2 < text.Length && char.IsDigit(text[pos + 2]))))
      {
        pos += 2;
        while (pos < text.Length && char.IsDigit(text[pos]))
          pos++;
      }
      var number = text.Substring(start, pos - start);
      if (!double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        throw new FormatException("\"" + number + "\" is not a number.");
      return value;
    }

    double ParseName()
    {
      int start = pos;
      while (pos < text.Length && char.IsLetterOrDigit(text[pos]))
        pos++;
      var name = text.Substring(start, pos - start).ToLowerInvariant();
      if (name == "pi")
        return Math.PI;
      if (name == "e")
        return Math.E;

      if (!Take('('))
        throw new FormatException("\"" + name + "\" is not a known name.");
      var args = new List<double>();
      if (!Take(')'))
      {
        do
          args.Add(ParseSum());
        while (Take(','));
        if (!Take(')'))
          throw new FormatException("A \")\" is missing after the arguments of " + name + ".");
      }
      return Call(name, args);
    }

    static double Call(string name, List<double> a)
    {
      void Need(int count)
      {
        if (a.Count != count)
          throw new FormatException(name + " takes " + count + (count == 1 ? " argument." : " arguments."));
      }

      switch (name)
      {
        case "sqrt": Need(1); return Math.Sqrt(a[0]);
        case "abs": Need(1); return Math.Abs(a[0]);
        case "floor": Need(1); return Math.Floor(a[0]);
        case "ceil": Need(1); return Math.Ceiling(a[0]);
        case "round":
          if (a.Count == 1)
            return Math.Round(a[0], MidpointRounding.AwayFromZero);
          Need(2);
          return Math.Round(a[0], Math.Max(0, Math.Min(15, (int)a[1])), MidpointRounding.AwayFromZero);
        case "min":
          if (a.Count < 1)
            throw new FormatException("min takes at least one argument.");
          return Fold(a, Math.Min);
        case "max":
          if (a.Count < 1)
            throw new FormatException("max takes at least one argument.");
          return Fold(a, Math.Max);
        case "sin": Need(1); return Math.Sin(a[0]);
        case "cos": Need(1); return Math.Cos(a[0]);
        case "tan": Need(1); return Math.Tan(a[0]);
        case "asin": Need(1); return Math.Asin(a[0]);
        case "acos": Need(1); return Math.Acos(a[0]);
        case "atan": Need(1); return Math.Atan(a[0]);
        case "log": Need(1); return Math.Log10(a[0]);
        case "ln": Need(1); return Math.Log(a[0]);
        case "exp": Need(1); return Math.Exp(a[0]);
        default:
          throw new FormatException("\"" + name + "\" is not a known function.");
      }
    }

    static double Fold(List<double> values, Func<double, double, double> pick)
    {
      double result = values[0];
      for (int i = 1; i < values.Count; i++)
        result = pick(result, values[i]);
      return result;
    }
  }
}
