using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Dofleche;

/// <summary>Code refusé ; le message est destiné au joueur.</summary>
public sealed class RouteCodeException(string message) : Exception(message);

/// <summary>
/// Route entière dans un code à copier, sans serveur : « DOF1- », la longueur (3 caractères), la somme de contrôle (5), puis la route.
/// La route contient les positions (une direction par étape), puis les notes, commentaires et lignes vides compressés s'il y en a.
/// </summary>
public static partial class RouteCode
{
    private const string Prefix = "DOF1-";
    private const int LengthSize = 3, SumSize = 5, HeaderSize = LengthSize + SumSize;
    private const int MaxText = 1 << 20; // un petit code fabriqué exprès ne doit pas remplir la mémoire
    private const string Digits = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";
    private const string BlankLine = "-"; // une note ne commence jamais par un tiret : RouteParser les retire
    private static readonly (int X, int Y)[] Directions = [(1, 0), (0, 1), (-1, 0), (0, -1)];

    [GeneratedRegex(@"DOF(\d{1,3})-")]
    private static partial Regex AnyPrefix();

    /// <summary>Le texte doit être un itinéraire valide. Sans les notes, il ne reste que les positions.</summary>
    public static string Encode(string text, bool notes = true)
    {
        var (steps, errors) = RouteParser.Parse(text);
        if (errors.Count > 0) throw new RouteCodeException(errors[0]);
        var bytes = new List<byte>();
        var extras = notes ? Extras(text, steps) : "";
        WriteSteps(steps, extras.Length > 0, bytes);
        if (extras.Length > 0) bytes.AddRange(Compress(extras));
        var body = Convert.ToBase64String(bytes.ToArray()).TrimEnd('=');
        if (body.Length >= 1 << (6 * LengthSize)) throw new RouteCodeException("Cette route est trop longue pour un code.");
        return Prefix + Number(body.Length, LengthSize) + Sum(body) + body;
    }

    /// <summary>Retrouve le texte de la route. Le code peut être entouré d'autre texte ou coupé par des retours à la ligne.</summary>
    public static string Decode(string input)
    {
        var code = string.Concat(input.Where(c => !char.IsWhiteSpace(c) && char.GetUnicodeCategory(c) != UnicodeCategory.Format));
        var prefix = AnyPrefix().Match(code);
        if (!prefix.Success) throw new RouteCodeException("Ce n'est pas un code Dofleche : un code court a 8 caractères, un code long commence par DOF1-.");
        if (prefix.Value != Prefix) throw new RouteCodeException("Ce code vient d'une autre version de Dofleche. Lance Updater.exe, puis réessaie.");
        code = code[(prefix.Index + Prefix.Length)..];
        if (code.Length < HeaderSize) throw new RouteCodeException("Le code est coupé : recopie-le en entier.");

        var length = 0;
        foreach (var c in code[..LengthSize]) length = length * 64 + Digits.IndexOf(c);
        var missing = length - (code.Length - HeaderSize);
        if (missing > 0) throw new RouteCodeException($"Il manque {missing} caractère{(missing > 1 ? "s" : "")} à la fin : recopie le code en entier.");
        // Un mauvais caractère dans la longueur donne un nombre faux, voire négatif.
        var body = length > 0 ? code.Substring(HeaderSize, length) : "";
        if (Sum(body) != code[LengthSize..HeaderSize]) throw new RouteCodeException("Le code contient une erreur : recopie-le.");
        try
        {
            return Read(Convert.FromBase64String(body.PadRight((body.Length + 3) / 4 * 4, '=')));
        }
        catch (Exception ex) when (ex is FormatException or InvalidDataException or IndexOutOfRangeException)
        {
            throw new RouteCodeException("Ce code ne contient pas une route valide.");
        }
    }

    private static string Number(int value, int size)
    {
        var digits = new char[size];
        for (var i = size - 1; i >= 0; i--, value /= 64) digits[i] = Digits[value % 64];
        return new string(digits);
    }

    private static string Sum(string body) =>
        Number(BitConverter.ToInt32(SHA256.HashData(Encoding.UTF8.GetBytes(body))) & ((1 << (6 * SumSize)) - 1), SumSize);

    /// <summary>Tout sauf les positions : une ligne par étape (sa note), commentaire ou ligne vide.</summary>
    private static string Extras(string text, List<Step> steps)
    {
        var next = 0;
        var lines = text.Trim().Split('\n').Select(l => l.Trim()).Select(line =>
            line.Length == 0 ? BlankLine
            : line[0] == '#' ? line
            : steps[next++].Note.Trim() is var note && note.StartsWith('#') ? " " + note : note); // l'espace la distingue d'un commentaire
        return string.Join('\n', lines).TrimEnd('\n');
    }

    private static string Read(byte[] bytes)
    {
        var (steps, position, hasExtras) = ReadSteps(bytes);
        var extras = hasExtras ? Decompress(bytes[position..]).Split('\n') : [];
        var result = new List<string>();
        var next = 0;
        foreach (var line in extras)
            if (line == BlankLine) result.Add("");
            else if (line.StartsWith('#')) result.Add(line);
            else if (next < steps.Count) result.Add($"{steps[next++]} {line.Trim()}".TrimEnd());
            else throw new InvalidDataException();
        result.AddRange(steps.Skip(next).Select(s => s.ToString()));
        return string.Join(Environment.NewLine, result);
    }

    // Chaque étape prend 2 bits : tout droit, à droite, à gauche, ou 3 suivi d'un bit : demi-tour (0) ou saut (1) vers une position écrite en entier.
    private static void WriteSteps(List<Step> steps, bool hasExtras, List<byte> bytes)
    {
        var used = 0;
        void Write(int value, int bits)
        {
            while (bits-- > 0)
            {
                if (used % 8 == 0) bytes.Add(0);
                bytes[^1] |= (byte)(((value >> bits) & 1) << (7 - used++ % 8));
            }
        }
        void WritePosition(Step step) { Write(step.X + 1024, 11); Write(step.Y + 1024, 11); }

        Write(hasExtras ? 1 : 0, 1);
        // Nombre d'étapes par groupes de 5 bits, chacun suivi d'un bit « il y en a d'autres ».
        for (var count = steps.Count; ; count >>= 5)
        {
            Write(count & 31, 5);
            Write(count > 31 ? 1 : 0, 1);
            if (count <= 31) break;
        }
        WritePosition(steps[0]);
        var direction = 0;
        for (var i = 1; i < steps.Count; i++)
        {
            var found = Array.IndexOf(Directions, (steps[i].X - steps[i - 1].X, steps[i].Y - steps[i - 1].Y));
            if (found < 0) { Write(7, 3); WritePosition(steps[i]); continue; }
            switch ((found - direction + 4) % 4)
            {
                case 0: Write(0, 2); break;
                case 1: Write(1, 2); break;
                case 3: Write(2, 2); break;
                default: Write(6, 3); break;
            }
            direction = found;
        }
    }

    private static (List<Step> Steps, int Position, bool HasExtras) ReadSteps(byte[] bytes)
    {
        var used = 0;
        int Next(int bits)
        {
            var value = 0;
            for (; bits > 0; bits--, used++) value = value << 1 | bytes[used / 8] >> (7 - used % 8) & 1;
            return value;
        }
        Step NextPosition()
        {
            int x = Next(11) - 1024, y = Next(11) - 1024;
            return Math.Abs(x) < 1000 && Math.Abs(y) < 1000 ? new(x, y, "") : throw new InvalidDataException();
        }

        var hasExtras = Next(1) == 1;
        int count = 0, shift = 0;
        do
        {
            if (shift > 20) throw new InvalidDataException();
            count |= Next(5) << shift;
            shift += 5;
        } while (Next(1) == 1);
        if (count < 2) throw new InvalidDataException();
        var steps = new List<Step> { NextPosition() };
        var direction = 0;
        while (steps.Count < count)
        {
            var turn = Next(2);
            if (turn == 3 && Next(1) == 1) { steps.Add(NextPosition()); continue; }
            direction = (direction + turn switch { 0 => 0, 1 => 1, 2 => 3, _ => 2 }) % 4;
            var (x, y) = Directions[direction];
            var step = new Step(steps[^1].X + x, steps[^1].Y + y, "");
            if (Math.Abs(step.X) > 999 || Math.Abs(step.Y) > 999) throw new InvalidDataException();
            steps.Add(step);
        }
        return (steps, (used + 7) / 8, hasExtras);
    }

    private static byte[] Compress(string text)
    {
        var source = Encoding.UTF8.GetBytes(text);
        if (source.Length > MaxText) throw new RouteCodeException("Cette route est trop longue pour un code.");
        var result = new byte[BrotliEncoder.GetMaxCompressedLength(source.Length)];
        if (!BrotliEncoder.TryCompress(source, result, out var written, quality: 11, window: 22)) throw new InvalidOperationException();
        return result[..written];
    }

    private static string Decompress(byte[] bytes)
    {
        var result = new byte[MaxText];
        return BrotliDecoder.TryDecompress(bytes, result, out var written) ? Encoding.UTF8.GetString(result, 0, written) : throw new InvalidDataException();
    }
}
