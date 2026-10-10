using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

public static class SubtitleSrtParser
{
    public static SubtitleAsset LoadFromFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return null;
        }

        return Parse(File.ReadAllText(filePath));
    }

    public static SubtitleAsset Parse(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        SubtitleAsset asset = ScriptableObject.CreateInstance<SubtitleAsset>();
        ParseInto(text, asset);
        return asset;
    }

    public static void ParseInto(string text, SubtitleAsset asset)
    {
        if (asset == null || string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        asset.lines.Clear();

        // SRT exports may contain extra blank lines or whitespace-only separators.
        string normalizedText = text.Replace("\r\n", "\n").Replace('\r', '\n').Trim('\uFEFF', ' ', '\t', '\n');
        string[] blocks = Regex.Split(normalizedText, @"\n[ \t]*\n(?:[ \t]*\n)*");
        for (int i = 0; i < blocks.Length; i++)
        {
            string[] lines = blocks[i].Trim().Split('\n');
            if (lines.Length < 3)
            {
                continue;
            }

            int.TryParse(lines[0].Trim(), out int index);
            string[] times = lines[1].Split(new[] { "-->" }, StringSplitOptions.None);
            if (times.Length != 2)
            {
                continue;
            }

            if (!TryParseTime(times[0], out float startTime)
                || !TryParseTime(times[1], out float endTime)
                || endTime < startTime)
            {
                Debug.LogWarning($"Skipping subtitle cue {index}: invalid timing '{lines[1]}'.");
                continue;
            }

            asset.lines.Add(new SubtitleLine
            {
                index = index,
                startTime = startTime,
                endTime = endTime,
                text = string.Join("\n", lines, 2, lines.Length - 2).Trim()
            });
        }
    }

    public static float ParseTime(string timeStr)
    {
        return TryParseTime(timeStr, out float seconds) ? seconds : 0f;
    }

    static bool TryParseTime(string timeStr, out float seconds)
    {
        seconds = 0f;
        if (string.IsNullOrWhiteSpace(timeStr))
        {
            return false;
        }

        timeStr = timeStr.Trim().Replace(',', '.');
        if (!TimeSpan.TryParse(timeStr, CultureInfo.InvariantCulture, out TimeSpan timeSpan)
            || timeSpan < TimeSpan.Zero)
        {
            return false;
        }

        seconds = (float)timeSpan.TotalSeconds;
        return true;
    }
}
