namespace AlchemyWizard.Models;

internal enum GameState
{
    SpellSelection,
    Battle,
    Puzzle,
    Victory,
    GameOver
}

internal enum Element
{
    Water,
    Fire,
    Air,
    Earth,
    Light,
    Dark,
    Cold
}

internal enum SpellEffect
{
    None,
    Stun,
    Blind,
    InstantKill
}

internal enum SpellVisual
{
    None,
    Bolt,
    Fog,
    Dust,
    Explosion,
    DeathBeam
}

internal sealed record Spell(
    string Name,
    Element[] RequiredElements,
    int MpCost,
    int Damage,
    SpellEffect Effect,
    Element DamageElement);

internal sealed record Monster(
    string Name,
    int MaxHp,
    Element Weakness,
    Element Resistance,
    Element RewardElement,
    string BackgroundKey,
    string SpriteKey);

internal sealed record Puzzle(string Title, string Question, string Answer, Element RewardElement)
{
    public static Puzzle CreateRune(Element reward, string answer)
    {
        var runes = new Dictionary<string, string>
        {
            ["~|~"] = "ОГОНЬ",
            ["()~"] = "ВОДА",
            ["<>+"] = "ВОЗДУХ",
            ["##^"] = "ЗЕМЛЯ",
            ["***"] = "СВЕТ",
            ["///"] = "ТЬМА"
        };
        var rune = runes.FirstOrDefault(x => x.Value == answer).Key ?? "()~";
        return new Puzzle("ГОЛОВОЛОМКА РУН", $"РУНА {rune} -> КАКОЙ ЭЛЕМЕНТ?", answer, reward);
    }

    public static Puzzle CreateAnagram(Element reward, string answer, Random random)
    {
        var chars = answer.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            var j = random.Next(i, chars.Length);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }
        return new Puzzle("АНАГРАММА", $"СОБЕРИТЕ СЛОВО: {new string(chars)}", answer, reward);
    }

    public static Puzzle CreateCaesar(Element reward, string answer, int shift)
    {
        const string alphabet = "АБВГДЕЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ";
        var encrypted = new string(answer.Select(ch =>
        {
            var i = alphabet.IndexOf(ch);
            return i < 0 ? ch : alphabet[(i + shift) % alphabet.Length];
        }).ToArray());
        return new Puzzle(
            "ШИФР ЦЕЗАРЯ",
            $"РАСШИФРУЙТЕ (+{shift}): {encrypted}\nАЛФАВИТ: {alphabet}",
            answer,
            reward);
    }
}
