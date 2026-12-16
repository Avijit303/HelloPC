using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using System.Text.RegularExpressions;

internal sealed class Profile
{
    internal string Wake;
    internal double Threshold;
    internal Dictionary<string, Action> Actions = new Dictionary<string, Action>(StringComparer.OrdinalIgnoreCase);
    internal Dictionary<string, string> Details = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    internal void Add(string name, string detail, Action action)
    {
        if (!Regex.IsMatch(name, @"^[a-zA-Z0-9]+( [a-zA-Z0-9]+)*$") || Actions.ContainsKey(name))
            throw new FormatException("Invalid or duplicate phrase: " + name);
        Actions.Add(name, action);
        Details.Add(name, detail);
    }

    internal void Read(string[] lines, Action<string> launch)
    {
        int line = 0;
        foreach (string raw in lines)
        {
            line++;
            string t = raw.Trim();
            if (t == "" || t.StartsWith("#"))
                continue;
            string[] f = Array.ConvertAll(t.Split('|'), x => x.Trim());
            try
            {
                if (f.Length == 2 && f[0] == "wake" && Wake == null && Regex.IsMatch(f[1], @"^[A-Za-z]+( [A-Za-z]+)*$"))
                {
                    Wake = f[1];
                    continue;
                }

                if (f.Length == 2 && f[0] == "confidence" && Threshold == 0 && double.TryParse(f[1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out Threshold) && Threshold >= 0.5 && Threshold <= 1)
                    continue;
                if (f.Length != 3)
                    throw new FormatException("Check setting and field count.");
                string target = f[2];
                Uri uri;
                if (f[0] == "site" && Uri.TryCreate(target, UriKind.Absolute, out uri) && uri.Scheme == "https" && uri.Host != "" && uri.UserInfo == "")
                    Add(f[1], target, () => launch(target));
                else if (f[0] == "app" && Regex.IsMatch(target, @"^[A-Za-z]:\\") && target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(target))
                    Add(f[1], target, () => launch(target));
                else if (f[0] == "routine")
                {
                    string[] names = Array.ConvertAll(target.Split(','), x => x.Trim());
                    if (names.Length > 6)
                        throw new FormatException("Maximum six actions.");
                    var steps = new List<Action>();
                    foreach (string n in names)
                    {
                        if (!Actions.ContainsKey(n) || Details[n].StartsWith("Routine:"))
                            throw new FormatException("Use an earlier single action: " + n);
                        steps.Add(Actions[n]);
                    }

                    Add(f[1], "Routine: " + target, () => steps.ForEach(a => a()));
                }
                else
                    throw new FormatException("Expected HTTPS site, existing local EXE or routine.");
            }
            catch (FormatException e)
            {
                throw new FormatException("Line " + line + ": " + e.Message);
            }
        }

        if (Wake == null || Threshold == 0)
            throw new FormatException("Include wake and confidence.");
    }

    internal string[] Phrases()
    {
        var phrases = new List<string>();
        foreach (string n in Actions.Keys)
            phrases.Add(Wake + " " + n);
        return phrases.ToArray();
    }

    internal string Match(string text)
    {
        string prefix = Wake + " ";
        if (!text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return null;
        string n = text.Substring(prefix.Length);
        return Actions.ContainsKey(n) ? n : null;
    }
}
