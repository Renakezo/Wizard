using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using AlchemyWizard.Models;

namespace AlchemyWizard.Core;

internal sealed class GameController
{
    private readonly Random _random = new();
    private KeyboardState _lastKeyboard;
    private MouseState _lastMouse;

    private const int PlayerMaxHp = 100;
    private const int PlayerMaxMp = 50;
    private const int PotionPrice = 12;
    private const int PotionHeal = 25;
    private const int MpRefillPrice = 5;

    public int PlayerHp { get; private set; } = PlayerMaxHp;
    public int PlayerMp { get; private set; } = PlayerMaxMp;
    public int Wins { get; private set; }
    public int MonsterHp { get; private set; }
    public int Coins { get; private set; }
    public int HpPotions { get; private set; } = 1;
    public bool PlayerTurn { get; private set; } = true;
    public GameState State { get; private set; } = GameState.SpellSelection;
    public Puzzle? CurrentPuzzle { get; private set; }
    public string PuzzleInput { get; private set; } = "";

    public IReadOnlyList<string> BattleLog => _battleLog;
    public IReadOnlyList<Element> UnlockedElements => _unlockedElements;
    public IReadOnlyList<Spell> Spellbook => _spellbook;
    public IReadOnlyList<int> SelectedSpellIndexes => _selectedSpellIndexes;
    public Monster CurrentMonster => _monsters[_monsterIndex];
    public IReadOnlyList<Monster> AllMonsters => _monsters;
    public bool ShowBestiary { get; private set; }
    public bool ShowHelpGuide { get; private set; } = true;

    private readonly List<string> _battleLog = new();
    private readonly List<Element> _unlockedElements = new() { Element.Water };
    private readonly List<Spell> _spellbook = new();
    private readonly List<Spell> _activeSpells = new();
    private readonly List<int> _selectedSpellIndexes = new();

    private int _monsterIndex;
    private int _monsterStunTurns;
    private int _monsterBlindTurns;
    private int _playerTurnBlockTurns;
    private bool _suppressMonsterDamageThisTurn;
    private bool _defenseStance;
    private bool _playerDamagedThisFrame;
    private bool _monsterDamagedThisFrame;
    public bool IsDefenseActive => _defenseStance;
    public bool PlayerDamagedThisFrame => _playerDamagedThisFrame;
    public bool MonsterDamagedThisFrame => _monsterDamagedThisFrame;
    public bool EndlessModeUnlocked { get; private set; }
    public bool SpellVisualTriggeredThisFrame { get; private set; }
    public SpellVisual ActiveSpellVisual { get; private set; } = SpellVisual.None;
    public int PlayerTurnBlockTurnsRemaining => _playerTurnBlockTurns;

    private readonly List<Monster> _monsters = new()
    {
        new Monster("БОЛОТНЫЙ СЛИЗЕНЬ", 50, Element.Fire, Element.Water, Element.Fire, "swamp", "slime"),
        new Monster("КАМЕННЫЙ ГОЛЕМ", 95, Element.Air, Element.Earth, Element.Air, "cave", "golem"),
        new Monster("ЛЕДЯНОЙ ПРИЗРАК", 120, Element.Earth, Element.Cold, Element.Light, "ice", "ghost"),
        new Monster("ТЕМНЫЙ МАГ", 140, Element.Light, Element.Dark, Element.Dark, "castle", "mage")
    };

    private readonly List<Spell> _allSpells = new()
    {
        new Spell("ВОЛНА", new[] { Element.Water }, 3, 12, SpellEffect.None, Element.Water),
        new Spell("ПАР", new[] { Element.Water, Element.Fire }, 8, 1, SpellEffect.Stun, Element.Fire),
        new Spell("ТУМАН", new[] { Element.Water, Element.Air }, 8, 2, SpellEffect.Blind, Element.Air),
        new Spell("МОЛНИЯ", new[] { Element.Fire, Element.Air }, 10, 15, SpellEffect.None, Element.Air),
        new Spell("ПЫЛЬ", new[] { Element.Earth, Element.Air }, 8, 1, SpellEffect.Stun, Element.Earth),
        new Spell("АННИГИЛЯЦИЯ", new[] { Element.Light, Element.Dark }, 15, 25, SpellEffect.None, Element.Light),
        new Spell("ВЗРЫВ", new[] { Element.Fire, Element.Fire }, 12, 20, SpellEffect.None, Element.Fire),
        new Spell("АВАДА КЕДАВРА", new[] { Element.Dark, Element.Light }, 20, 999, SpellEffect.InstantKill, Element.Dark)
    };

    public void Initialize()
    {
        UnlockAvailableSpells();
        ResetSelection();
        StartBattle();
    }

    public void Update(KeyboardState keyboard, MouseState mouse)
    {
        _playerDamagedThisFrame = false;
        _monsterDamagedThisFrame = false;
        SpellVisualTriggeredThisFrame = false;
        ActiveSpellVisual = SpellVisual.None;
        HandleDeveloperHotkeys(keyboard);
        HandleBestiaryToggle(keyboard);
        HandleHelpToggle(keyboard);

        if (ShowBestiary || ShowHelpGuide)
        {
            _lastKeyboard = keyboard;
            _lastMouse = mouse;
            return;
        }

        switch (State)
        {
            case GameState.SpellSelection:
                UpdateSpellSelection(keyboard, mouse);
                break;
            case GameState.Battle:
                UpdateBattle(keyboard);
                break;
            case GameState.Puzzle:
                UpdatePuzzle(keyboard);
                break;
            case GameState.Victory:
            case GameState.GameOver:
                if (Pressed(keyboard, Keys.Enter))
                {
                    RestartGame();
                }
                break;
        }

        _lastKeyboard = keyboard;
        _lastMouse = mouse;
    }

    public static string ToRu(Element element) => element switch
    {
        Element.Water => "ВОДА",
        Element.Fire => "ОГОНЬ",
        Element.Air => "ВОЗДУХ",
        Element.Earth => "ЗЕМЛЯ",
        Element.Light => "СВЕТ",
        Element.Dark => "ТЬМА",
        Element.Cold => "ХОЛОД",
        _ => element.ToString().ToUpperInvariant()
    };

    private void UpdateSpellSelection(KeyboardState keyboard, MouseState mouse)
    {
        if (Pressed(keyboard, Keys.B)) TryBuyPotion();
        if (Pressed(keyboard, Keys.M)) TryBuyMpRefill();

        if (mouse.LeftButton == ButtonState.Pressed && _lastMouse.LeftButton == ButtonState.Released)
        {
            var p = mouse.Position;
            if (TryGetSpellRowIndexAt(p, out var clickedIndex))
            {
                ToggleSpellSelectionIndex(clickedIndex);
            }
            else if (SpellSelectionStartBattleButton.Contains(p))
            {
                ConfirmSpellSelection();
            }
        }

        for (var i = 0; i < Math.Min(_spellbook.Count, 9); i++)
        {
            if (!SpellHotkeyPressed(keyboard, i)) continue;
            ToggleSpellSelectionIndex(i);
        }

        if (Pressed(keyboard, Keys.Enter) || Pressed(keyboard, Keys.Space))
        {
            ConfirmSpellSelection();
        }
    }

    private void ToggleSpellSelectionIndex(int index)
    {
        if (index < 0 || index >= _spellbook.Count) return;
        if (_selectedSpellIndexes.Contains(index)) _selectedSpellIndexes.Remove(index);
        else if (_selectedSpellIndexes.Count < 5) _selectedSpellIndexes.Add(index);
    }

    private void ConfirmSpellSelection()
    {
        if (State != GameState.SpellSelection) return;
        if (_selectedSpellIndexes.Count == 0) _selectedSpellIndexes.Add(0);
        _activeSpells.Clear();
        foreach (var idx in _selectedSpellIndexes) _activeSpells.Add(_spellbook[idx]);
        AddLog("БОЙ НАЧАЛСЯ.");
        State = GameState.Battle;
    }

    public static readonly Rectangle SpellSelectionStartBattleButton = new(215, 468, 770, 44);

    public static Rectangle SpellSelectionRowRectOverlay(int spellIndex)
    {
        var y = 210 + spellIndex * 34 - 4;
        return new Rectangle(215, y, 770, 28);
    }

    public static Rectangle SpellSelectionRowRectRightPanel(int spellIndex)
    {
        var y = 270 + spellIndex * 24;
        return new Rectangle(810, y, 360, 22);
    }

    private bool TryGetSpellRowIndexAt(Point p, out int index)
    {
        index = -1;
        var count = Math.Min(_spellbook.Count, 9);
        for (var i = 0; i < count; i++)
        {
            var row = SpellSelectionRowRectOverlay(i);
            if (row.Contains(p))
            {
                index = i;
                return true;
            }
        }

        for (var i = 0; i < count; i++)
        {
            var row = SpellSelectionRowRectRightPanel(i);
            if (row.Contains(p))
            {
                index = i;
                return true;
            }
        }

        return false;
    }

    private void UpdateBattle(KeyboardState keyboard)
    {
        if (!PlayerTurn)
        {
            MonsterTurn();
            return;
        }

        if (_playerTurnBlockTurns > 0)
        {
            AddLog($"БЛОК ХОДОВ! ОСТАЛОСЬ ПРОПУСКОВ: {_playerTurnBlockTurns}");
            _playerTurnBlockTurns--;
            PlayerTurn = false;
            return;
        }

        if (Pressed(keyboard, Keys.D))
        {
            UseDefenseStance();
            return;
        }

        if (Pressed(keyboard, Keys.B))
        {
            TryBuyPotion();
            return;
        }

        if (Pressed(keyboard, Keys.H))
        {
            TryUsePotion();
            return;
        }
        if (Pressed(keyboard, Keys.M))
        {
            TryBuyMpRefill();
            return;
        }

        for (var i = 0; i < Math.Min(_activeSpells.Count, 9); i++)
        {
            if (SpellHotkeyPressed(keyboard, i))
            {
                CastSpell(_activeSpells[i]);
                break;
            }
        }
    }

    private void UpdatePuzzle(KeyboardState keyboard)
    {
        if (CurrentPuzzle is null) return;
        foreach (var key in keyboard.GetPressedKeys())
        {
            if (_lastKeyboard.IsKeyDown(key)) continue;
            if (key == Keys.Back && PuzzleInput.Length > 0) { PuzzleInput = PuzzleInput[..^1]; continue; }
            if (key == Keys.Space) { PuzzleInput += " "; continue; }
            if (key == Keys.Enter) { CheckPuzzleAnswer(); continue; }
            var c = KeyToChar(key, keyboard);
            if (c != '\0') PuzzleInput += c;
        }
    }

    private void CheckPuzzleAnswer()
    {
        if (CurrentPuzzle is null) return;
        var normalizedInput = NormalizePuzzleText(PuzzleInput);
        var normalizedAnswer = NormalizePuzzleText(CurrentPuzzle.Answer);
        if (!string.Equals(normalizedInput, normalizedAnswer, StringComparison.Ordinal))
        {
            AddLog("НЕВЕРНЫЙ ОТВЕТ.");
            return;
        }

        _unlockedElements.Add(CurrentPuzzle.RewardElement);
        AddLog($"НОВЫЙ ЭЛЕМЕНТ: {ToRu(CurrentPuzzle.RewardElement)}");
        UnlockAvailableSpells();
        CurrentPuzzle = null;
        PuzzleInput = "";

        if (Wins >= 4 && !EndlessModeUnlocked)
        {
            EndlessModeUnlocked = true;
            AddLog("ОТКРЫТ БЕСКОНЕЧНЫЙ РЕЖИМ.");
            UnlockAvailableSpells();
        }
        State = GameState.SpellSelection;
        ResetSelection();
        StartBattle();
    }

    private void CastSpell(Spell spell)
    {
        if (PlayerMp < spell.MpCost) { AddLog($"НЕ ХВАТАЕТ MP: {spell.Name}"); return; }
        PlayerMp -= spell.MpCost;

        var damage = spell.Damage;
        var monster = CurrentMonster;
        if (spell.Effect != SpellEffect.InstantKill)
        {
            if (spell.DamageElement == monster.Weakness) damage = (int)Math.Ceiling(damage * 1.5f);
            else if (spell.DamageElement == monster.Resistance) damage = (int)Math.Ceiling(damage * 0.5f);
        }
        else
        {
            damage = MonsterHp;
        }

        MonsterHp -= damage;
        _monsterDamagedThisFrame = true;
        AddLog($"{spell.Name} НАНОСИТ {damage}");
        TriggerSpellVisual(spell);
        if (spell.Effect == SpellEffect.Stun)
        {
            _monsterStunTurns = _random.Next(2, 4);
            AddLog($"ОГЛУШЕНИЕ: {_monsterStunTurns} ХОДА.");
        }
        if (spell.Effect == SpellEffect.Blind)
        {
            _monsterBlindTurns = 2;
            AddLog("ОСЛЕПЛЕНИЕ: 2 ХОДА.");
        }
        else if (spell.Effect == SpellEffect.InstantKill)
        {
            AddLog("МГНОВЕННОЕ УНИЧТОЖЕНИЕ!");
        }

        if (MonsterHp <= 0) { HandleVictory(); return; }
        PlayerTurn = false;
    }

    private void MonsterTurn()
    {
        if (_monsterStunTurns > 0)
        {
            _monsterStunTurns--;
            AddLog($"ВРАГ ОГЛУШЕН И ПРОПУСКАЕТ ХОД. ОСТАЛОСЬ: {_monsterStunTurns}");
            PlayerTurn = true;
            return;
        }
        if (_monsterBlindTurns > 0 && _random.NextDouble() < 0.5) { _monsterBlindTurns--; AddLog("ВРАГ ПРОМАХНУЛСЯ."); PlayerTurn = true; return; }
        if (_monsterBlindTurns > 0) _monsterBlindTurns--;

        if (_suppressMonsterDamageThisTurn)
        {
            _suppressMonsterDamageThisTurn = false;
            AddLog("ЗЕЛЬЕ СРАБОТАЛО: ВРАГ НЕ НАНЕС УРОН В ЭТОТ ХОД.");
            PlayerTurn = true;
            return;
        }

        if (_defenseStance)
        {
            _defenseStance = false;
            if (_random.NextDouble() < 0.6)
            {
                AddLog("ЗАЩИТА СРАБОТАЛА: УРОН ИЗБЕЖАН.");
                PlayerTurn = true;
                return;
            }

            AddLog("ЗАЩИТА НЕ СРАБОТАЛА.");
        }

        var damage = Wins switch
        {
            0 => _random.Next(4, 8),
            1 => _random.Next(5, 9),
            2 => _random.Next(6, 10),
            _ => _random.Next(7, 11)
        };
        PlayerHp -= damage;
        _playerDamagedThisFrame = true;
        AddLog($"{CurrentMonster.Name} НАНОСИТ {damage}");
        if (PlayerHp <= 0) { PlayerHp = 0; State = GameState.GameOver; AddLog("ВЫ ПРОИГРАЛИ."); return; }
        TryApplyStrongMonsterTurnBlock();
        PlayerTurn = true;
    }

    private bool IsStrongMonster() =>
        CurrentMonster.MaxHp >= 100 || EndlessModeUnlocked;

    private void TryApplyStrongMonsterTurnBlock()
    {
        if (!IsStrongMonster()) return;
        if (_random.NextDouble() >= 0.12) return;
        _playerTurnBlockTurns = 2;
        AddLog("МОНСТР БЛОКИРУЕТ ХОДЫ: 2 РАЗА!");
    }

    private void HandleVictory()
    {
        Wins++;
        MonsterHp = 0;
        PlayerMp = PlayerMaxMp;
        AddLog("ПОБЕДА. MP ПОЛНОСТЬЮ ВОССТАНОВЛЕНО.");

        if (_random.NextDouble() < 0.3)
        {
            var heal = _random.Next(15, 26);
            PlayerHp = Math.Min(PlayerMaxHp, PlayerHp + heal);
            AddLog($"БОНУС HP +{heal}");
        }

        var droppedCoins = _random.Next(12, 27);
        Coins += droppedCoins;
        AddLog($"ВЫ ПОЛУЧИЛИ {droppedCoins} МОНЕТ.");

        var reward = CurrentMonster.RewardElement;
        if (!_unlockedElements.Contains(reward))
        {
            CurrentPuzzle = CreatePuzzle(reward);
            PuzzleInput = "";
            State = GameState.Puzzle;
            return;
        }

        if (Wins >= 4 && !EndlessModeUnlocked)
        {
            EndlessModeUnlocked = true;
            AddLog("ОТКРЫТ БЕСКОНЕЧНЫЙ РЕЖИМ.");
            UnlockAvailableSpells();
        }
        State = GameState.SpellSelection;
        ResetSelection();
        StartBattle();
    }

    private Puzzle CreatePuzzle(Element reward)
    {
        var answer = ToRu(reward);
        var type = _random.Next(0, 2);
        return type switch
        {
            0 => Puzzle.CreateAnagram(reward, answer, _random),
            _ => Puzzle.CreateCaesar(reward, answer, 2)
        };
    }

    private void UnlockAvailableSpells()
    {
        foreach (var spell in _allSpells)
        {
            if (_spellbook.Contains(spell)) continue;
            if (spell.Effect == SpellEffect.InstantKill && !EndlessModeUnlocked) continue;
            if (!spell.RequiredElements.All(e => _unlockedElements.Contains(e))) continue;
            _spellbook.Add(spell);
            AddLog($"НОВОЕ ЗАКЛИНАНИЕ: {spell.Name}");
        }
    }

    private void ResetSelection()
    {
        _selectedSpellIndexes.Clear();
        if (_spellbook.Count > 0) _selectedSpellIndexes.Add(0);
    }

    private void StartBattle()
    {
        _monsterIndex = Wins < _monsters.Count ? Wins : _random.Next(0, _monsters.Count);
        MonsterHp = CurrentMonster.MaxHp;
        _monsterBlindTurns = 0;
        _monsterStunTurns = 0;
        _playerTurnBlockTurns = 0;
        _suppressMonsterDamageThisTurn = false;
        PlayerTurn = true;
    }

    private void RestartGame()
    {
        PlayerHp = PlayerMaxHp;
        PlayerMp = PlayerMaxMp;
        Wins = 0;
        Coins = 0;
        HpPotions = 1;
        EndlessModeUnlocked = false;
        ShowHelpGuide = false;
        ShowBestiary = false;
        _playerTurnBlockTurns = 0;
        _suppressMonsterDamageThisTurn = false;
        _battleLog.Clear();
        _unlockedElements.Clear();
        _unlockedElements.Add(Element.Water);
        _spellbook.Clear();
        _activeSpells.Clear();
        State = GameState.SpellSelection;
        UnlockAvailableSpells();
        ResetSelection();
        StartBattle();
    }

    private bool Pressed(KeyboardState current, Keys key) =>
        current.IsKeyDown(key) && !_lastKeyboard.IsKeyDown(key);

    private void AddLog(string message)
    {
        _battleLog.Add(message.ToUpperInvariant());
        if (_battleLog.Count > 8) _battleLog.RemoveAt(0);
    }

    private void TryBuyPotion()
    {
        if (Coins < PotionPrice) { AddLog($"НЕ ХВАТАЕТ МОНЕТ ДЛЯ ЗЕЛЬЯ: {Coins}/{PotionPrice}."); return; }
        Coins -= PotionPrice;
        HpPotions++;
        AddLog($"КУПЛЕНО ЗЕЛЬЕ HP. ТЕПЕРЬ ЗЕЛИЙ: {HpPotions}");
    }

    private void TryBuyMpRefill()
    {
        if (PlayerMp >= PlayerMaxMp) { AddLog("MP УЖЕ ПОЛНОЕ."); return; }
        if (Coins < MpRefillPrice) { AddLog("НЕ ХВАТАЕТ МОНЕТ ДЛЯ MP."); return; }
        Coins -= MpRefillPrice;
        PlayerMp = PlayerMaxMp;
        AddLog("MP ПОЛНОСТЬЮ ВОССТАНОВЛЕНО ЗА МОНЕТЫ.");
    }

    private void TryUsePotion()
    {
        if (HpPotions <= 0) { AddLog("ЗЕЛЬЯ ЗАКОНЧИЛИСЬ."); return; }
        if (PlayerHp >= PlayerMaxHp) { AddLog("HP УЖЕ ПОЛНОЕ."); return; }
        HpPotions--;
        PlayerHp = Math.Min(PlayerMaxHp, PlayerHp + PotionHeal);
        AddLog($"ИСПОЛЬЗОВАНО ЗЕЛЬЕ: +{PotionHeal} HP.");
        _suppressMonsterDamageThisTurn = true;
        PlayerTurn = false;
    }

    private void UseDefenseStance()
    {
        _defenseStance = true;
        var mpGain = _random.Next(5, 11);
        PlayerMp = Math.Min(PlayerMaxMp, PlayerMp + mpGain);
        AddLog($"РЕЖИМ ЗАЩИТЫ: +{mpGain} MP, ШАНС 60% ИЗБЕЖАТЬ УРОН.");
        PlayerTurn = false;
    }

    private void HandleDeveloperHotkeys(KeyboardState keyboard)
    {
        if (Pressed(keyboard, Keys.F5)) { PlayerHp = PlayerMaxHp; AddLog("DEV: HP ВОССТАНОВЛЕНО."); }
        if (Pressed(keyboard, Keys.F6)) { PlayerMp = PlayerMaxMp; AddLog("DEV: MP ВОССТАНОВЛЕНО."); }
    }

    private void HandleHelpToggle(KeyboardState keyboard)
    {
        if (ShowHelpGuide && Pressed(keyboard, Keys.Escape))
        {
            ShowHelpGuide = false;
            return;
        }

        if (Pressed(keyboard, Keys.I))
        {
            ShowHelpGuide = !ShowHelpGuide;
            if (ShowHelpGuide)
            {
                ShowBestiary = false;
            }
        }
    }

    private void HandleBestiaryToggle(KeyboardState keyboard)
    {
        if (ShowBestiary && Pressed(keyboard, Keys.Escape))
        {
            ShowBestiary = false;
            return;
        }

        if (Pressed(keyboard, Keys.Tab))
        {
            ShowBestiary = !ShowBestiary;
            if (ShowBestiary)
            {
                ShowHelpGuide = false;
            }
        }
    }

    private void TriggerSpellVisual(Spell spell)
    {
        SpellVisualTriggeredThisFrame = true;
        ActiveSpellVisual = spell.Name switch
        {
            "МОЛНИЯ" => SpellVisual.Bolt,
            "ТУМАН" => SpellVisual.Fog,
            "ПЫЛЬ" => SpellVisual.Dust,
            "ВЗРЫВ" => SpellVisual.Explosion,
            "АВАДА КЕДАВРА" => SpellVisual.DeathBeam,
            _ => SpellVisual.Bolt
        };
    }

    private static string NormalizePuzzleText(string text) =>
        text.Trim().ToUpperInvariant().Replace('Ё', 'Е');

    private bool SpellHotkeyPressed(KeyboardState keyboard, int index)
    {
        var topRow = Keys.D1 + index;
        var numpad = Keys.NumPad1 + index;
        return Pressed(keyboard, topRow) || Pressed(keyboard, numpad);
    }

    private static char KeyToChar(Keys key, KeyboardState keyboard)
    {
        var shift = keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift);
        if (RuLayoutMap.TryGetValue(key, out var ru))
        {
            return shift ? char.ToUpperInvariant(ru) : ru;
        }
        return key switch
        {
            >= Keys.D0 and <= Keys.D9 => (char)('0' + (key - Keys.D0)),
            _ => '\0'
        };
    }

    private static readonly Dictionary<Keys, char> RuLayoutMap = new()
    {
        [Keys.Q] = 'й', [Keys.W] = 'ц', [Keys.E] = 'у', [Keys.R] = 'к', [Keys.T] = 'е', [Keys.Y] = 'н',
        [Keys.U] = 'г', [Keys.I] = 'ш', [Keys.O] = 'щ', [Keys.P] = 'з', [Keys.OemOpenBrackets] = 'х',
        [Keys.OemCloseBrackets] = 'ъ', [Keys.A] = 'ф', [Keys.S] = 'ы', [Keys.D] = 'в', [Keys.F] = 'а',
        [Keys.G] = 'п', [Keys.H] = 'р', [Keys.J] = 'о', [Keys.K] = 'л', [Keys.L] = 'д', [Keys.OemSemicolon] = 'ж',
        [Keys.OemQuotes] = 'э', [Keys.Z] = 'я', [Keys.X] = 'ч', [Keys.C] = 'с', [Keys.V] = 'м', [Keys.B] = 'и',
        [Keys.N] = 'т', [Keys.M] = 'ь', [Keys.OemComma] = 'б', [Keys.OemPeriod] = 'ю', [Keys.OemQuestion] = '.',
        [Keys.OemTilde] = 'ё'
    };
}
