using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using AlchemyWizard.Core;
using AlchemyWizard.Models;
using AlchemyWizard.UI;

namespace AlchemyWizard;

public class Game1 : Game
{
    private readonly GraphicsDeviceManager _graphics;
    private readonly GameController _controller = new();
    private KeyboardState _lastKeyboard;
    private bool _windowedFullscreen;
    private Point _windowedSize = new(1200, 700);

    private SpriteBatch _spriteBatch = null!;
    private Texture2D _pixel = null!;
    private PixelFont _font = null!;

    private Texture2D _playerSprite = null!;
    private readonly Dictionary<string, Texture2D> _monsterSprites = new();
    private readonly Dictionary<string, Texture2D> _backgrounds = new();
    private readonly Dictionary<Element, Texture2D> _elementIcons = new();
    private readonly Dictionary<SpellVisual, Texture2D> _spellFxSheets = new();
    private readonly Dictionary<SpellVisual, int> _spellFxFrames = new();
    private float _animTime;
    private float _playerHitFlash;
    private float _monsterHitFlash;
    private float _spellAnimTimer;
    private SpellVisual _spellVisual = SpellVisual.None;
    private const float SpellAnimDuration = 0.32f;

    public Game1()
    {
        _graphics = new GraphicsDeviceManager(this);
        IsMouseVisible = true;
        Window.Title = "AlchemyWizard";
        _graphics.PreferredBackBufferWidth = 1200;
        _graphics.PreferredBackBufferHeight = 700;
    }

    protected override void Initialize()
    {
        _controller.Initialize();
        base.Initialize();
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _pixel = new Texture2D(GraphicsDevice, 1, 1);
        _pixel.SetData(new[] { Color.White });
        _font = new PixelFont(_spriteBatch, _pixel);

        _playerSprite = LoadTextureOrFallback("Assets/Sprites/player.png", Color.CornflowerBlue, 64, 64);
        _monsterSprites["slime"] = LoadTextureOrFallback("Assets/Sprites/slime.png", new Color(64, 150, 76), 64, 64);
        _monsterSprites["golem"] = LoadTextureOrFallback("Assets/Sprites/golem.png", new Color(120, 110, 90), 64, 64);
        _monsterSprites["ghost"] = LoadTextureOrFallback("Assets/Sprites/ghost.png", new Color(160, 220, 255), 64, 64);
        _monsterSprites["mage"] = LoadTextureOrFallback("Assets/Sprites/mage.png", new Color(80, 60, 130), 64, 64);

        _backgrounds["swamp"] = LoadTextureOrFallback("Assets/Backgrounds/swamp.png", new Color(40, 70, 50), 760, 400);
        _backgrounds["cave"] = LoadTextureOrFallback("Assets/Backgrounds/cave.png", new Color(55, 55, 60), 760, 400);
        _backgrounds["ice"] = LoadTextureOrFallback("Assets/Backgrounds/ice.png", new Color(70, 100, 120), 760, 400);
        _backgrounds["castle"] = LoadTextureOrFallback("Assets/Backgrounds/castle.png", new Color(45, 35, 60), 760, 400);

        foreach (var e in Enum.GetValues<Element>())
        {
            _elementIcons[e] = LoadTextureOrFallback($"Assets/Icons/{e.ToString().ToLowerInvariant()}.png", ElementColor(e), 32, 32);
        }

        LoadSpellFxSheets();
    }

    protected override void Update(GameTime gameTime)
    {
        var keyboard = Keyboard.GetState();

        if (keyboard.IsKeyDown(Keys.F11) && !_lastKeyboard.IsKeyDown(Keys.F11))
        {
            ToggleWindowedFullscreen();
        }

        var dt = (float)gameTime.ElapsedGameTime.TotalSeconds;
        _animTime += dt;

        _controller.Update(keyboard, Mouse.GetState());

        if (keyboard.IsKeyDown(Keys.Escape) && !_controller.ShowBestiary && !_controller.ShowHelpGuide)
        {
            Exit();
        }
        if (_controller.PlayerDamagedThisFrame) _playerHitFlash = 0.2f;
        if (_controller.MonsterDamagedThisFrame) _monsterHitFlash = 0.2f;
        if (_controller.SpellVisualTriggeredThisFrame)
        {
            _spellVisual = _controller.ActiveSpellVisual;
            _spellAnimTimer = SpellAnimDuration;
        }
        _playerHitFlash = Math.Max(0f, _playerHitFlash - dt);
        _monsterHitFlash = Math.Max(0f, _monsterHitFlash - dt);
        _spellAnimTimer = Math.Max(0f, _spellAnimTimer - dt);
        if (_spellAnimTimer <= 0f) _spellVisual = SpellVisual.None;
        _lastKeyboard = keyboard;
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(20, 25, 35));
        _spriteBatch.Begin(samplerState: SamplerState.PointClamp);

        DrawBattlefield();
        DrawTopPanel();
        DrawRightPanel();
        DrawLogPanel();
        DrawStateOverlay();
        if (_controller.ShowBestiary)
        {
            DrawMonsterBestiary();
        }
        if (_controller.ShowHelpGuide)
        {
            DrawHelpGuide();
        }

        _spriteBatch.End();
        base.Draw(gameTime);
    }

    private void DrawBattlefield()
    {
        var monster = _controller.CurrentMonster;
        _spriteBatch.Draw(_backgrounds[monster.BackgroundKey], new Rectangle(20, 70, 760, 400), Color.White);

        var playerOffset = (int)(MathF.Sin(_animTime * 3f) * 3f);
        var monsterOffset = (int)(MathF.Sin(_animTime * 2.4f + 1.2f) * 3f);
        var playerColor = _playerHitFlash > 0 ? Color.IndianRed : Color.White;
        var monsterColor = _monsterHitFlash > 0 ? Color.OrangeRed : Color.White;

        _spriteBatch.Draw(_playerSprite, new Rectangle(120, 290 + playerOffset, 64, 64), playerColor);
        _font.Draw("МАГ", new Vector2(120, 360), Color.White, 2);

        _spriteBatch.Draw(_monsterSprites[monster.SpriteKey], new Rectangle(560, 190 + monsterOffset, 64, 64), monsterColor);
        _font.Draw(monster.Name, new Vector2(500, 260), Color.White, 2);

        DrawBar(new Rectangle(40, 30, 300, 20), _controller.PlayerHp, 100, Color.LimeGreen);
        DrawBar(new Rectangle(420, 30, 300, 20), _controller.MonsterHp, monster.MaxHp, Color.OrangeRed);
        DrawSpellAnimation();
    }

    private void DrawTopPanel()
    {
        DrawRect(new Rectangle(20, 10, 1160, 50), new Color(28, 34, 44));
        _font.Draw($"HP {_controller.PlayerHp}/100   MP {_controller.PlayerMp}/50", new Vector2(30, 22), Color.White, 2);
        _font.Draw($"МОНЕТЫ {_controller.Coins}   ЗЕЛЬЯ {_controller.HpPotions}", new Vector2(430, 22), Color.Gold, 2);
        _font.Draw($"HP МОНСТРА {_controller.MonsterHp}/{_controller.CurrentMonster.MaxHp}", new Vector2(730, 22), Color.OrangeRed, 2);
        _font.Draw(_controller.IsDefenseActive ? "ЗАЩИТА: АКТИВНА" : "ЗАЩИТА: НЕТ", new Vector2(1010, 22), _controller.IsDefenseActive ? Color.LightGreen : Color.LightGray, 1);
        if (_controller.EndlessModeUnlocked)
        {
            _font.Draw("РЕЖИМ: БЕСКОНЕЧНЫЙ", new Vector2(1000, 34), Color.MediumPurple, 1);
        }
        if (_controller.PlayerTurnBlockTurnsRemaining > 0)
        {
            _font.Draw($"БЛОК ХОДОВ: {_controller.PlayerTurnBlockTurnsRemaining}", new Vector2(1000, 46), Color.IndianRed, 1);
        }
    }

    private void DrawRightPanel()
    {
        DrawRect(new Rectangle(800, 70, 380, 400), new Color(32, 38, 48));
        DrawCenteredText("ЭЛЕМЕНТЫ", new Rectangle(800, 74, 380, 22), Color.White, 2);

        for (var i = 0; i < _controller.UnlockedElements.Count; i++)
        {
            var x = 815 + (i % 2) * 170;
            var y = 112 + (i / 2) * 42;
            var element = _controller.UnlockedElements[i];
            _spriteBatch.Draw(_elementIcons[element], new Rectangle(x, y, 32, 32), Color.White);
            _font.Draw(GameController.ToRu(element), new Vector2(x + 40, y + 8), Color.White, 1);
        }

        DrawCenteredText("ЗАКЛИНАНИЯ", new Rectangle(800, 247, 380, 22), Color.White, 2);
        for (var i = 0; i < _controller.Spellbook.Count; i++)
        {
            var row = GameController.SpellSelectionRowRectRightPanel(i);
            var selected = _controller.SelectedSpellIndexes.Contains(i);
            DrawRect(row, selected ? new Color(98, 79, 31) : new Color(60, 64, 79));
            var spell = _controller.Spellbook[i];
            DrawFittedText($"{i + 1}. {spell.Name} MP {spell.MpCost}", new Rectangle(row.X + 6, row.Y + 4, row.Width - 12, row.Height - 4), Color.White, 1);
        }

        _font.Draw("B - КУПИТЬ ЗЕЛЬЕ (12)", new Vector2(815, 452), Color.LightGreen, 1);
        _font.Draw("M - MP ПОЛНОСТЬЮ (5)", new Vector2(815, 468), Color.LightBlue, 1);
    }

    private void DrawLogPanel()
    {
        DrawRect(new Rectangle(20, 490, 1160, 190), new Color(25, 30, 40));
        _font.Draw("ЖУРНАЛ БОЯ", new Vector2(30, 500), Color.White, 2);
        for (var i = 0; i < _controller.BattleLog.Count; i++)
        {
            DrawFittedText($"- {_controller.BattleLog[i]}", new Rectangle(30, 530 + i * 18, 1120, 16), Color.LightGray, 1);
        }

        if (_controller.State == GameState.Battle)
        {
            _font.Draw("В БОЮ: 1-9/NUM1-9 ЗАКЛИНАНИЯ, D - ЗАЩИТА, H - HP, M - MP", new Vector2(290, 500), Color.LightBlue, 1);
        }
        DrawFittedText("DEV: F5-HP F6-MP | I-ИНСТРУКЦИЯ | TAB-СПРАВОЧНИК | F11-ФУЛЛСКРИН", new Rectangle(420, 518, 740, 16), Color.Orange, 1);
    }

    private void DrawStateOverlay()
    {
        switch (_controller.State)
        {
            case GameState.SpellSelection:
                DrawSpellSelectionOverlay();
                break;
            case GameState.Puzzle when _controller.CurrentPuzzle is not null:
                DrawOverlay($"{_controller.CurrentPuzzle.Title}\n{_controller.CurrentPuzzle.Question}\nОТВЕТ: {_controller.PuzzleInput}_");
                break;
            case GameState.Victory:
                DrawOverlay("ВЫ ПОБЕДИЛИ ВСЕХ БОССОВ\nENTER - НАЧАТЬ ЗАНОВО");
                break;
            case GameState.GameOver:
                DrawOverlay("ПОРАЖЕНИЕ\nENTER - НОВАЯ ПОПЫТКА");
                break;
        }
    }

    private void DrawOverlay(string text)
    {
        DrawRect(new Rectangle(180, 140, 840, 380), new Color(15, 18, 28, 220));
        var lines = text.ToUpperInvariant().Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            _font.Draw(lines[i], new Vector2(220, 200 + i * 28), Color.White, 2);
        }
    }

    private void DrawSpellAnimation()
    {
        if (_spellVisual == SpellVisual.None || _spellAnimTimer <= 0f) return;
        if (!_spellFxSheets.TryGetValue(_spellVisual, out var sheet)) return;

        var totalFrames = _spellFxFrames[_spellVisual];
        var progress = 1f - (_spellAnimTimer / SpellAnimDuration);
        var frame = Math.Clamp((int)(progress * totalFrames), 0, totalFrames - 1);
        var frameWidth = sheet.Width / totalFrames;
        var source = new Rectangle(frame * frameWidth, 0, frameWidth, sheet.Height);
        var target = _spellVisual switch
        {
            SpellVisual.Bolt => new Rectangle(210, 230, 390, 110),
            SpellVisual.Fog => new Rectangle(390, 150, 280, 170),
            SpellVisual.Dust => new Rectangle(410, 165, 250, 150),
            SpellVisual.Explosion => new Rectangle(470, 155, 190, 190),
            SpellVisual.DeathBeam => new Rectangle(200, 140, 420, 210),
            _ => new Rectangle(420, 170, 220, 140)
        };
        _spriteBatch.Draw(sheet, target, source, Color.White);
    }

    private void LoadSpellFxSheets()
    {
        RegisterFx(SpellVisual.Bolt, "Assets/Effects/bolt_strip.png", Color.Yellow);
        RegisterFx(SpellVisual.Fog, "Assets/Effects/fog_strip.png", new Color(180, 190, 210));
        RegisterFx(SpellVisual.Dust, "Assets/Effects/dust_strip.png", new Color(140, 120, 85));
        RegisterFx(SpellVisual.Explosion, "Assets/Effects/explosion_strip.png", Color.OrangeRed);
        RegisterFx(SpellVisual.DeathBeam, "Assets/Effects/deathbeam_strip.png", Color.LimeGreen);
    }

    private void RegisterFx(SpellVisual visual, string path, Color fallbackColor)
    {
        const int frames = 6;
        _spellFxFrames[visual] = frames;
        _spellFxSheets[visual] = LoadFxStripOrFallback(path, fallbackColor, frames, 64, 64);
    }

    private Texture2D LoadFxStripOrFallback(string path, Color color, int frames, int frameWidth, int frameHeight)
    {
        try
        {
            if (File.Exists(path))
            {
                using var stream = File.OpenRead(path);
                return Texture2D.FromStream(GraphicsDevice, stream);
            }
        }
        catch
        {
            // fallback below
        }

        var tex = new Texture2D(GraphicsDevice, frames * frameWidth, frameHeight);
        var data = new Color[tex.Width * tex.Height];
        for (var f = 0; f < frames; f++)
        {
            var intensity = (float)(f + 1) / frames;
            var radius = 6 + f * 4;
            var centerX = f * frameWidth + frameWidth / 2;
            var centerY = frameHeight / 2;
            for (var y = 0; y < frameHeight; y++)
            {
                for (var x = 0; x < frameWidth; x++)
                {
                    var dx = x - frameWidth / 2;
                    var dy = y - frameHeight / 2;
                    var dist = MathF.Sqrt(dx * dx + dy * dy);
                    var idx = y * tex.Width + f * frameWidth + x;
                    if (dist <= radius)
                    {
                        data[idx] = new Color(color.R, color.G, color.B) * intensity;
                    }
                    else
                    {
                        data[idx] = Color.Transparent;
                    }
                }
            }
        }
        tex.SetData(data);
        return tex;
    }

    private void DrawSpellSelectionOverlay()
    {
        DrawRect(new Rectangle(180, 110, 840, 430), new Color(15, 18, 28, 220));
        DrawCenteredText("ВЫБОР ЗАКЛИНАНИЙ (ДО 5)", new Rectangle(180, 136, 840, 24), Color.White, 2);
        DrawCenteredText("ЛКМ ПО СТРОКЕ - ВЫБРАТЬ, ЛКМ НАЧАТЬ БОЙ", new Rectangle(180, 168, 840, 18), Color.LightBlue, 1);
        DrawCenteredText("1-9/NUM1-9 ИЛИ ENTER/SPACE - КАК РАНЬШЕ", new Rectangle(180, 184, 840, 18), Color.LightGray, 1);

        for (var i = 0; i < _controller.Spellbook.Count; i++)
        {
            var row = GameController.SpellSelectionRowRectOverlay(i);
            var selected = _controller.SelectedSpellIndexes.Contains(i);
            DrawRect(row, selected ? new Color(90, 80, 30) : new Color(42, 48, 60));
            DrawSelectionCheckbox(new Rectangle(row.X + 10, row.Y + 6, 16, 16), selected);
            var spell = _controller.Spellbook[i];
            DrawFittedText($"{i + 1}. {spell.Name} MP {spell.MpCost}", new Rectangle(row.X + 34, row.Y + 4, row.Width - 40, row.Height - 4), Color.White, 1);
        }

        var start = GameController.SpellSelectionStartBattleButton;
        DrawRect(start, new Color(50, 90, 60));
        DrawCenteredText("НАЧАТЬ БОЙ (ЛКМ / ENTER)", start, Color.White, 1);
    }

    private void DrawCenteredText(string text, Rectangle rect, Color color, int scale)
    {
        var size = _font.Measure(text, scale);
        var x = rect.X + Math.Max(0, (rect.Width - size.X) / 2);
        var y = rect.Y + Math.Max(0, (rect.Height - size.Y) / 2);
        _font.Draw(text, new Vector2(x, y), color, scale);
    }

    private void DrawFittedText(string text, Rectangle rect, Color color, int scale)
    {
        var normalized = text;
        while (normalized.Length > 1 && _font.Measure(normalized, scale).X > rect.Width)
        {
            normalized = normalized[..^1];
        }

        if (normalized.Length < text.Length && normalized.Length > 3)
        {
            normalized = normalized[..^3] + "...";
        }

        _font.Draw(normalized, new Vector2(rect.X, rect.Y), color, scale);
    }

    private void DrawSelectionCheckbox(Rectangle rect, bool selected)
    {
        DrawRect(rect, new Color(55, 60, 72));
        if (selected)
        {
            DrawRect(new Rectangle(rect.X + 3, rect.Y + 7, rect.Width - 6, 2), Color.LimeGreen);
            DrawRect(new Rectangle(rect.X + 7, rect.Y + 3, 2, rect.Height - 6), Color.LimeGreen);
        }
    }

    private void DrawHelpGuide()
    {
        DrawRect(new Rectangle(120, 40, 960, 620), new Color(12, 16, 26, 240));
        DrawCenteredText("ИНСТРУКЦИЯ ДЛЯ НОВИЧКА", new Rectangle(120, 52, 960, 28), Color.White, 2);
        DrawCenteredText("I ИЛИ ESC - ЗАКРЫТЬ", new Rectangle(120, 78, 960, 18), Color.LightGray, 1);

        var lines = new[]
        {
            "ЦЕЛЬ: ПОБЕДИТЬ МОНСТРОВ, ОТКРЫТЬ ЭЛЕМЕНТЫ И ЗАКЛИНАНИЯ",
            "ПОСЛЕ 4 БОССОВ - БЕСКОНЕЧНЫЙ РЕЖИМ",
            "",
            "УПРАВЛЕНИЕ:",
            "ЛКМ - ВЫБОР ЗАКЛИНАНИЙ, 1-9 - КАСТ В БОЮ",
            "H - ЗЕЛЬЕ HP, D - ЗАЩИТА, B/M - ПОКУПКИ",
            "TAB - СПРАВОЧНИК МОНСТРОВ, F11 - НА ВЕСЬ ЭКРАН",
            "",
            "СТРАТЕГИЯ:",
            "1. СМОТРИ СЛАБОСТЬ МОНСТРА В TAB",
            "2. БЕРИ ЗАКЛИНАНИЯ ПО СЛАБОСТИ, НЕ ПО УСТОЙЧ.",
            "3. СЛИЗЕНЬ: ОГОНЬ. ГОЛЕМ: ВОЗДУХ. ПРИЗРАК: ЗЕМЛЯ",
            "4. ТЕМНЫЙ МАГ: СВЕТ, ПОТОМ АВАДА КЕДАВРА",
            "5. ОГЛУШЕНИЕ/ТУМАН - КОГДА МАЛО HP",
            "6. ЗЕЛЬЕ ДАЕТ ЛЕЧЕНИЕ И БЛОК УРОНА НА ХОД",
            "7. КОПИ МОНЕТЫ: ЗЕЛЬЯ И MP СПАСАЮТ В ДЛИННОМ БОЮ",
            "8. ПОСЛЕ ПОБЕДЫ РЕШАЙ ГОЛОВОЛОМКУ ДЛЯ НОВОГО ЭЛЕМЕНТА"
        };

        for (var i = 0; i < lines.Length; i++)
        {
            if (string.IsNullOrEmpty(lines[i])) continue;
            var color = lines[i].StartsWith("СТРАТЕГИЯ") || lines[i].StartsWith("УПРАВЛЕНИЕ") || lines[i].StartsWith("ЦЕЛЬ")
                ? Color.Gold
                : Color.White;
            DrawFittedText(lines[i], new Rectangle(150, 108 + i * 22, 900, 18), color, 1);
        }
    }

    private void DrawMonsterBestiary()
    {
        DrawRect(new Rectangle(140, 60, 920, 580), new Color(12, 16, 26, 235));
        DrawCenteredText("СПРАВОЧНИК МОНСТРОВ", new Rectangle(140, 72, 920, 28), Color.White, 2);
        DrawCenteredText("TAB - ЗАКРЫТЬ", new Rectangle(140, 98, 920, 18), Color.LightGray, 1);
        DrawCenteredText("СЛАБОСТЬ: +50% УРОНА   УСТОЙЧ.: -50% УРОНА", new Rectangle(140, 116, 920, 18), Color.Gold, 1);

        for (var i = 0; i < _controller.AllMonsters.Count; i++)
        {
            var monster = _controller.AllMonsters[i];
            var cardY = 148 + i * 118;
            var card = new Rectangle(170, cardY, 860, 108);
            var isCurrent = monster.Name == _controller.CurrentMonster.Name && _controller.State == GameState.Battle;
            DrawRect(card, isCurrent ? new Color(55, 50, 30) : new Color(34, 40, 52));

            _spriteBatch.Draw(_monsterSprites[monster.SpriteKey], new Rectangle(card.X + 12, card.Y + 22, 64, 64), Color.White);
            DrawFittedText(monster.Name, new Rectangle(card.X + 88, card.Y + 10, card.Width - 100, 18), Color.White, 1);
            DrawFittedText($"HP {monster.MaxHp}", new Rectangle(card.X + 88, card.Y + 28, 200, 16), Color.LightGray, 1);
            DrawFittedText($"СЛАБОСТЬ: {GameController.ToRu(monster.Weakness)}", new Rectangle(card.X + 88, card.Y + 46, 360, 16), Color.LimeGreen, 1);
            DrawFittedText($"УСТОЙЧ.: {GameController.ToRu(monster.Resistance)}", new Rectangle(card.X + 88, card.Y + 64, 360, 16), Color.IndianRed, 1);
            DrawFittedText($"НАГРАДА: {GameController.ToRu(monster.RewardElement)}", new Rectangle(card.X + 88, card.Y + 82, 360, 16), Color.Gold, 1);

            var spellsHint = GetRecommendedSpells(monster);
            DrawFittedText(spellsHint, new Rectangle(card.X + 460, card.Y + 46, 390, 50), Color.LightBlue, 1);
        }
    }

    private static string GetRecommendedSpells(Monster monster)
    {
        return monster.Name switch
        {
            "БОЛОТНЫЙ СЛИЗЕНЬ" => "ЛУЧШЕ: ПАР, МОЛНИЯ, ВЗРЫВ",
            "КАМЕННЫЙ ГОЛЕМ" => "ЛУЧШЕ: ТУМАН, МОЛНИЯ, ПЫЛЬ",
            "ЛЕДЯНОЙ ПРИЗРАК" => "ЛУЧШЕ: ПЫЛЬ, АННИГИЛЯЦИЯ",
            "ТЕМНЫЙ МАГ" => "ЛУЧШЕ: АННИГИЛЯЦИЯ, АВАДА КЕДАВРА",
            _ => "ИСПОЛЬЗУЙТЕ ЭЛЕМЕНТ СЛАБОСТИ"
        };
    }

    private void ToggleWindowedFullscreen()
    {
        _windowedFullscreen = !_windowedFullscreen;
        if (_windowedFullscreen)
        {
            _windowedSize = new Point(_graphics.PreferredBackBufferWidth, _graphics.PreferredBackBufferHeight);
            var mode = GraphicsDevice.Adapter.CurrentDisplayMode;
            Window.IsBorderless = true;
            _graphics.PreferredBackBufferWidth = mode.Width;
            _graphics.PreferredBackBufferHeight = mode.Height;
        }
        else
        {
            Window.IsBorderless = false;
            _graphics.PreferredBackBufferWidth = _windowedSize.X;
            _graphics.PreferredBackBufferHeight = _windowedSize.Y;
        }

        _graphics.ApplyChanges();
    }

    private Texture2D LoadTextureOrFallback(string path, Color fallback, int width, int height)
    {
        try
        {
            if (File.Exists(path))
            {
                using var stream = File.OpenRead(path);
                return Texture2D.FromStream(GraphicsDevice, stream);
            }
        }
        catch
        {
            // use fallback texture
        }

        var texture = new Texture2D(GraphicsDevice, width, height);
        texture.SetData(Enumerable.Repeat(fallback, width * height).ToArray());
        return texture;
    }

    private void DrawRect(Rectangle rect, Color color) => _spriteBatch.Draw(_pixel, rect, color);

    private void DrawBar(Rectangle rect, int value, int max, Color fill)
    {
        DrawRect(rect, Color.DarkSlateGray);
        var width = max <= 0 ? 0 : (int)(rect.Width * MathHelper.Clamp((float)value / max, 0f, 1f));
        if (width > 0)
        {
            DrawRect(new Rectangle(rect.X, rect.Y, width, rect.Height), fill);
        }
    }

    private static Color ElementColor(Element e) => e switch
    {
        Element.Water => Color.DodgerBlue,
        Element.Fire => Color.IndianRed,
        Element.Air => Color.LightGray,
        Element.Earth => new Color(122, 92, 61),
        Element.Light => Color.Gold,
        Element.Dark => new Color(83, 66, 112),
        Element.Cold => Color.LightCyan,
        _ => Color.White
    };
}
