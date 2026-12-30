using System;
using System.Globalization;
using System.Text;
using Il2CppSystem.Collections.Generic;
using UnityEngine;

namespace GrimKeepComboCalculator;

/// <summary>
/// Draws a small in-game layer with the live attack and defense preview.
/// All numbers come from the game's own combat stats, so item, dice, and hero
/// bonuses are already included.
/// </summary>
public sealed class OverlayBehaviour : MonoBehaviour
{
    private const int PlayerTurnState = 2;
    private const float LookupInterval = 0.5f;

    private const float BaseWidth = 420f;
    private const float MinWidth = 260f;
    private const float MinHeight = 140f;
    private const float DragHeaderHeight = 44f;
    private const float ResizeHitSize = 22f;

    private static readonly Color PanelTint = new Color(0.075f, 0.065f, 0.085f, 0.94f);
    private static readonly Color Gold = new Color(0.86f, 0.71f, 0.42f, 1f);
    private static readonly Color TitleText = new Color(0.95f, 0.92f, 0.85f, 1f);
    private static readonly Color BodyText = new Color(0.80f, 0.78f, 0.75f, 1f);
    private static readonly Color MutedText = new Color(0.57f, 0.55f, 0.55f, 1f);
    private static readonly Color AttackColor = new Color(1f, 0.86f, 0.63f, 1f);
    private static readonly Color DefenseColor = new Color(0.66f, 0.85f, 0.96f, 1f);
    private static readonly Color WarningColor = new Color(0.98f, 0.67f, 0.35f, 1f);
    private static readonly Color DeadlyColor = new Color(1f, 0.32f, 0.32f, 1f);
    private static readonly Color PoisonColor = new Color(0.35f, 0.92f, 0.42f, 1f);
    private static readonly Color ArmoredColor = new Color(0.72f, 0.72f, 0.74f, 1f);
    private static readonly Color StrongColor = new Color(1f, 1f, 1f, 1f);

    private CombatStateManager _combatState;
    private float _nextLookupTime;

    private bool _visible;
    private int _damage;
    private int _dicePoints;
    private int _comboPoints;
    private int _multiplier;
    private int _defense;
    private string _attackCombos = "";
    private string _defenseCombos = "";
    private CombatPreview _preview;
    private string _previewSnapshot = "";

    private bool _positionReady;
    private float _panelX;
    private float _panelY;
    private float _panelWidth = -1f;
    private float _panelHeight = -1f;
    private bool _dragging;
    private Vector2 _dragOffset;
    private bool _resizing;
    private Vector2 _resizeStartMouse;
    private float _resizeStartWidth;
    private float _resizeStartHeight;

    private GUIStyle _panelStyle;

    private float _lastGuiErrorTime;
    private string _lastLoggedSnapshot = "";
    private string _lastStateLog = "";
    private string _lastUpdateLog = "";
    private bool _updateButtonLogged;

    public OverlayBehaviour(IntPtr pointer) : base(pointer)
    {
    }

    private void Update()
    {
        try
        {
            CheckForUpdateNotice();

            if (ComboCalculatorPlugin.ShowOverlay == null || !ComboCalculatorPlugin.ShowOverlay.Value)
            {
                Hide();
                return;
            }

            float now = Time.unscaledTime;
            if (_combatState == null || now >= _nextLookupTime)
            {
                _nextLookupTime = now + LookupInterval;
                _combatState = UnityEngine.Object.FindObjectOfType<CombatStateManager>();
            }

            if (_combatState == null)
            {
                Hide();
                _lastStateLog = "";
                return;
            }

            LogStateTransition(_combatState);

            if ((int)_combatState.currentCombatState != PlayerTurnState)
            {
                Hide();
                return;
            }

            CombatManager combatManager = _combatState.combatManager;
            DiceController diceController = _combatState.diceController;
            if (combatManager == null || diceController == null || combatManager.playerHandler == null)
            {
                Hide();
                return;
            }

            // These are the same final values the game shows and commits:
            // damage = (Dice Points + Combo Points) x Mult, and defense is
            // the player's currentDefense stat after all modifications.
            _damage = diceController.CurrentTotalDamage;
            _dicePoints = diceController.CurrentDicePoints;
            _comboPoints = diceController.CurrentComboPoints;
            _multiplier = diceController.BaseMultiplier;
            _defense = combatManager.playerHandler.CurrentDefenseValue;
            _attackCombos = JoinCombos(diceController.CurrentAttackCombos);
            _defenseCombos = JoinCombos(_combatState.CurrentDefenseCombos);

            int selectedCount = -1;
            try
            {
                selectedCount = _combatState.currentSelectedDice != null ? _combatState.currentSelectedDice.Count : -1;
            }
            catch
            {
                selectedCount = -1;
            }

            int health = combatManager.playerHandler.currentHealth;
            int gold = combatManager.playerHandler.currentGold;
            string statusSignature = StatusSignature(combatManager.playerStatusEffectsHandler) + "|" + StatusSignature(combatManager.enemyStatusEffectsHandler);
            string previewSnapshot = $"{_damage}|{_dicePoints}|{_comboPoints}|{_multiplier}|{_defense}|{_attackCombos}|{_defenseCombos}|{selectedCount}|{health}|{gold}|{statusSignature}";
            if (_preview == null || previewSnapshot != _previewSnapshot)
            {
                _previewSnapshot = previewSnapshot;
                try
                {
                    ItemManager itemManager = null;
                    try
                    {
                        itemManager = GameManager.Instance != null ? GameManager.Instance.ItemManager : null;
                    }
                    catch
                    {
                        itemManager = null;
                    }

                    _preview = CombatPreview.Build(_combatState, combatManager, diceController, itemManager);
                    ComboCalculatorPlugin.ModLog.LogInfo($"PROJ attack={_preview.Damage} defense={_preview.Defense} dice={_preview.DicePoints} combo={_preview.ComboPoints} mult={_preview.Mult} health={_preview.HealthBefore}->{_preview.HealthAfter} healing={_preview.Healing} gold={_preview.GoldBefore}->{_preview.GoldAfter} poisonEnemy={_preview.PoisonOnEnemy} poisonPlayer={_preview.PoisonOnPlayer} status=[{string.Join(" ; ", _preview.StatusLines)}] | atkLines=[{string.Join(" ; ", _preview.AttackLines)}] defLines=[{string.Join(" ; ", _preview.DefenseLines)}] healLines=[{string.Join(" ; ", _preview.HealingLines)}]");
                }
                catch (Exception ex)
                {
                    _preview = CombatPreview.CreateFallback(_damage, _dicePoints, _comboPoints, _multiplier, _defense);
                    ComboCalculatorPlugin.ModLog.LogDebug($"Item preview skipped: {ex.GetType().Name}");
                }
            }

            if (!_visible)
            {
                _positionReady = false;
                _dragging = false;
                _resizing = false;
            }

            _visible = true;

            string snapshot = $"{_damage}|{_dicePoints}|{_comboPoints}|{_multiplier}|{_defense}";
            if (snapshot != _lastLoggedSnapshot)
            {
                _lastLoggedSnapshot = snapshot;
                ComboCalculatorPlugin.ModLog.LogDebug(
                    $"Live preview: attack={_damage} (dice={_dicePoints}, combo={_comboPoints}, mult={_multiplier}), defense={_defense}");
            }
        }
        catch (Exception ex)
        {
            // Scene changes can invalidate cached IL2CPP object pointers.
            // Drop the reference and find the next combat state on the next frame.
            _visible = false;
            _combatState = null;
            _nextLookupTime = 0f;
            _lastLoggedSnapshot = "";
            _preview = null;
            _previewSnapshot = "";
            ComboCalculatorPlugin.ModLog.LogDebug($"Overlay update skipped: {ex.GetType().Name}");
        }
    }

    private void CheckForUpdateNotice()
    {
        try
        {
            UpdateChecker.Poll();
            string status = UpdateChecker.GetStatus();
            if (string.IsNullOrEmpty(status) || status == _lastUpdateLog)
            {
                return;
            }

            _lastUpdateLog = status;
            if (status.StartsWith("ok:", StringComparison.Ordinal))
            {
                string latest = status.Substring(3);
                if (UpdateChecker.IsUpdateAvailable(out string updateVersion))
                {
                    ComboCalculatorPlugin.ModLog.LogInfo($"Update v{updateVersion} is available: {UpdateChecker.ReleasePageUrl}");
                }
                else
                {
                    ComboCalculatorPlugin.ModLog.LogInfo($"Update check OK. Installed v{ComboCalculatorPlugin.PluginVersion}; latest GitHub release is v{latest}.");
                }
            }
            else
            {
                string reason = status.Substring(status.IndexOf(':') + 1);
                ComboCalculatorPlugin.ModLog.LogInfo($"Update check failed ({reason}). The mod tries again later.");
            }
        }
        catch
        {
        }
    }

    private void LogStateTransition(CombatStateManager csm)
    {
        try
        {
            CombatManager cm = csm.combatManager;
            if (cm == null || cm.playerHandler == null || cm.enemyHandler == null)
            {
                return;
            }

            int state = (int)csm.currentCombatState;
            string enemyHealth = "?";
            string enemyDefense = "?";
            try
            {
                enemyHealth = cm.enemyHandler.currentHealth.ToString();
            }
            catch
            {
            }

            try
            {
                enemyDefense = cm.enemyHandler.CurrentDefenseValue.ToString();
            }
            catch
            {
            }

            string stateLog = $"state={(CommonEnums.CombatState)state}({state}) turn={csm.currentTurn} pHealth={cm.playerHandler.currentHealth} pGold={cm.playerHandler.currentGold} pDefense={cm.playerHandler.CurrentDefenseValue} eHealth={enemyHealth} eDefense={enemyDefense}";
            if (stateLog != _lastStateLog)
            {
                _lastStateLog = stateLog;
                ComboCalculatorPlugin.ModLog.LogInfo("STATE " + stateLog);
            }
        }
        catch (Exception ex)
        {
            ComboCalculatorPlugin.ModLog.LogDebug($"State log skipped: {ex.GetType().Name}");
        }
    }

    private void Hide()
    {
        if (_visible)
        {
            _visible = false;
            _dragging = false;
            _resizing = false;
            _lastLoggedSnapshot = "";
            _preview = null;
            _previewSnapshot = "";
        }
    }

    private void OnGUI()
    {
        DrawUpdateButton();

        if (!_visible)
        {
            return;
        }

        try
        {
            float scale = Mathf.Clamp(Screen.height / 1080f, 0.8f, 2.2f);
            EnsurePanelStyle();

            if (!_positionReady)
            {
                LoadPanelLayout();
            }

            float maxWidth = Mathf.Max(MinWidth, Screen.width / scale);
            _panelWidth = Mathf.Clamp(_panelWidth, MinWidth, maxWidth);
            float width = _panelWidth * scale;

            // Measure the wrapped content first, so the panel grows to fit it.
            float naturalHeight = LayoutContent(0f, 0f, width, scale, false);
            float minHeight = _panelHeight > 0f ? _panelHeight * scale : 0f;
            float height = Mathf.Max(naturalHeight, Mathf.Max(minHeight, MinHeight * scale));

            if (!_positionReady)
            {
                InitializePosition(scale, width, height);
            }

            ClampPanel(width, height);
            HandleDrag(width, height, scale, naturalHeight);

            Rect panelRect = new Rect(_panelX, _panelY, width, height);

            Color oldBackground = GUI.backgroundColor;
            GUI.backgroundColor = PanelTint;
            GUI.Box(panelRect, GUIContent.none, _panelStyle);
            GUI.backgroundColor = oldBackground;

            LayoutContent(panelRect.x, panelRect.y, width, scale, true);
            DrawResizeGrip(panelRect, scale);
        }
        catch (Exception ex)
        {
            float now = Time.unscaledTime;
            if (now - _lastGuiErrorTime > 5f)
            {
                _lastGuiErrorTime = now;
                ComboCalculatorPlugin.ModLog.LogDebug($"Overlay draw skipped: {ex.GetType().Name}: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Draws a small update button in the top-right corner outside your combat
    /// turn (the main menu and other non-combat screens). A click starts the
    /// in-game update: download, checksum check, and DLL swap.
    /// </summary>
    private void DrawUpdateButton()
    {
        try
        {
            if (_visible || !UpdateChecker.IsUpdateAvailable(out string updateVersion))
            {
                return;
            }

            string zipUrl;
            string checksumUrl;
            if (!UpdateChecker.TryGetUpdateAssets(out zipUrl, out checksumUrl))
            {
                return;
            }

            string targetPath = ComboCalculatorPlugin.PluginPath;
            if (string.IsNullOrEmpty(targetPath))
            {
                return;
            }

            if (!_updateButtonLogged)
            {
                _updateButtonLogged = true;
                ComboCalculatorPlugin.ModLog.LogInfo($"In-game update: update button shown for v{updateVersion}.");
            }

            float scale = Mathf.Clamp(Screen.height / 1080f, 0.8f, 2.2f);
            ModSelfUpdater.UpdateState state = ModSelfUpdater.State;
            string label;
            if (state == ModSelfUpdater.UpdateState.Busy)
            {
                label = "Downloading update...";
            }
            else if (state == ModSelfUpdater.UpdateState.Done)
            {
                label = "Restart GrimKeep to finish";
            }
            else if (state == ModSelfUpdater.UpdateState.Failed)
            {
                label = "Update failed. Click to retry";
            }
            else
            {
                label = $"Update to v{updateVersion}";
            }

            EnsurePanelStyle();
            GUIStyle textStyle = GUI.skin.label;
            ApplyStyle(textStyle, 13f * scale, FontStyle.Bold, TextAnchor.MiddleCenter, TitleText, false);
            float textWidth = textStyle.CalcSize(new GUIContent(label)).x;
            float width = Mathf.Max(190f * scale, textWidth + 28f * scale);
            float height = 36f * scale;
            Rect rect = new Rect(Screen.width - width - 16f * scale, 16f * scale, width, height);

            Color oldBackground = GUI.backgroundColor;
            GUI.backgroundColor = state == ModSelfUpdater.UpdateState.Failed
                ? new Color(0.42f, 0.14f, 0.12f, 0.96f)
                : PanelTint;
            GUI.Box(rect, GUIContent.none, _panelStyle);
            GUI.backgroundColor = oldBackground;

            DrawLabel(rect, label, 13f * scale, FontStyle.Bold, state == ModSelfUpdater.UpdateState.Failed ? WarningColor : Gold, TextAnchor.MiddleCenter);

            if (state == ModSelfUpdater.UpdateState.Failed && !string.IsNullOrEmpty(ModSelfUpdater.Message))
            {
                GUIStyle messageStyle = GUI.skin.label;
                ApplyStyle(messageStyle, 10f * scale, FontStyle.Normal, TextAnchor.UpperRight, BodyText, true);
                float messageHeight = messageStyle.CalcHeight(new GUIContent(ModSelfUpdater.Message), width);
                GUI.Label(new Rect(rect.x, rect.yMax + 4f * scale, width, messageHeight), ModSelfUpdater.Message, messageStyle);
            }

            if (state == ModSelfUpdater.UpdateState.Busy || state == ModSelfUpdater.UpdateState.Done)
            {
                return;
            }

            Event current = Event.current;
            if (current != null && current.type == EventType.MouseDown && current.button == 0 && rect.Contains(current.mousePosition))
            {
                current.Use();
                if (ModSelfUpdater.Start(updateVersion, targetPath, zipUrl, checksumUrl))
                {
                    ComboCalculatorPlugin.ModLog.LogInfo($"In-game update: downloading v{updateVersion}...");
                }
            }
        }
        catch (Exception ex)
        {
            float now = Time.unscaledTime;
            if (now - _lastGuiErrorTime > 5f)
            {
                _lastGuiErrorTime = now;
                ComboCalculatorPlugin.ModLog.LogDebug($"Update button draw skipped: {ex.GetType().Name}: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Draws (or only measures, when draw is false) the full panel content and
    /// returns the total height in pixels. All text wraps inside the panel width.
    /// </summary>
    private float LayoutContent(float panelX, float panelY, float width, float scale, bool draw)
    {
        float left = panelX + 21f * scale;
        float contentWidth = Mathf.Max(60f, width - 42f * scale);
        float y = panelY + 14f * scale;

        // Header. The hint moves to a second line when the panel is too narrow.
        string hintText = "DRAG · RESIZE CORNER";
        GUIStyle measureStyle = GUI.skin.label;
        ApplyStyle(measureStyle, 12f * scale, FontStyle.Bold, TextAnchor.MiddleLeft, TitleText, false);
        float titleWidth = measureStyle.CalcSize(new GUIContent("COMBO CALCULATOR")).x;
        ApplyStyle(measureStyle, 9f * scale, FontStyle.Normal, TextAnchor.MiddleRight, MutedText, false);
        float hintWidth = measureStyle.CalcSize(new GUIContent(hintText)).x;
        bool hintFitsRight = titleWidth + hintWidth + 8f * scale <= contentWidth;
        float headerHeight = 18f * scale;
        if (draw)
        {
            DrawLabel(new Rect(left, y, contentWidth, 18f * scale), "COMBO CALCULATOR", 12f * scale, FontStyle.Bold, TitleText, TextAnchor.MiddleLeft);
            if (hintFitsRight)
            {
                DrawLabel(new Rect(left, y, contentWidth, 18f * scale), hintText, 9f * scale, FontStyle.Normal, MutedText, TextAnchor.MiddleRight);
            }
            else
            {
                DrawLabel(new Rect(left, y + 16f * scale, contentWidth, 14f * scale), hintText, 9f * scale, FontStyle.Normal, MutedText, TextAnchor.MiddleLeft);
            }
        }

        if (!hintFitsRight)
        {
            headerHeight += 14f * scale;
        }

        y += headerHeight + 12f * scale;

        int shownDamage = _preview != null ? _preview.Damage : _damage;
        int shownDice = _preview != null ? _preview.DicePoints : _dicePoints;
        int shownCombo = _preview != null ? _preview.ComboPoints : _comboPoints;
        int shownMult = _preview != null ? _preview.Mult : _multiplier;
        int shownDefense = _preview != null ? _preview.Defense : _defense;
        int shownHealing = _preview != null ? _preview.Healing : 0;
        int shownPoison = _preview != null ? _preview.PoisonOnEnemy : 0;

        // Attack
        y = DrawWrapped(left, y, contentWidth, "ATTACK", 11f * scale, FontStyle.Bold, Gold, draw);
        y += 1f * scale;
        string attackSuffix = shownPoison > 0 ? "(+" + FormatNumber(shownPoison) + ")" : "";
        y = DrawTotal(left, y, contentWidth, FormatNumber(shownDamage), AttackColor, attackSuffix, PoisonColor, 35f * scale, draw);
        y += 2f * scale;
        y = DrawWrapped(
            left, y, contentWidth,
            $"Dice {FormatNumber(shownDice)}  +  Combo {FormatNumber(shownCombo)}   ×   Mult {FormatNumber(shownMult)}",
            13f * scale, FontStyle.Normal, TitleText, draw);
        y += 1f * scale;
        string attackDetail = _attackCombos.Length > 0 ? _attackCombos : "No attack combo selected";
        y = DrawWrapped(left, y, contentWidth, attackDetail, 11f * scale, FontStyle.Italic, BodyText, draw);
        y += 5f * scale;

        if (_preview != null && _preview.AttackLines.Count > 0)
        {
            for (int i = 0; i < _preview.AttackLines.Count; i++)
            {
                string line = _preview.AttackLines[i];
                Color lineColor = line.StartsWith("Not in total: ") ? WarningColor : (line.Contains("→") ? TitleText : BodyText);
                y = DrawWrapped(left, y, contentWidth, line, 11f * scale, FontStyle.Normal, lineColor, draw);
                y += 1f * scale;
            }
        }
        else
        {
            y = DrawWrapped(left, y, contentWidth, "No attack item bonuses for this selection", 11f * scale, FontStyle.Italic, MutedText, draw);
        }

        y += 11f * scale;

        // Defense
        y = DrawWrapped(left, y, contentWidth, "DEFENSE", 11f * scale, FontStyle.Bold, Gold, draw);
        y += 1f * scale;
        y = DrawWrapped(left, y, contentWidth, FormatNumber(shownDefense), 35f * scale, FontStyle.Bold, DefenseColor, draw);
        y += 2f * scale;
        y = DrawWrapped(left, y, contentWidth, "Unselected dice + combo points, with all bonuses", 13f * scale, FontStyle.Normal, TitleText, draw);
        y += 1f * scale;
        string defenseDetail = _defenseCombos.Length > 0 ? "Defense combos: " + _defenseCombos : "Dice pips only, plus all bonuses";
        y = DrawWrapped(left, y, contentWidth, defenseDetail, 11f * scale, FontStyle.Italic, BodyText, draw);
        y += 5f * scale;

        if (_preview != null && _preview.DefenseLines.Count > 0)
        {
            for (int i = 0; i < _preview.DefenseLines.Count; i++)
            {
                string line = _preview.DefenseLines[i];
                Color lineColor = line.StartsWith("Not in total: ") ? WarningColor : BodyText;
                y = DrawWrapped(left, y, contentWidth, line, 11f * scale, FontStyle.Normal, lineColor, draw);
                y += 1f * scale;
            }
        }
        else
        {
            y = DrawWrapped(left, y, contentWidth, "No defense item bonuses for this selection", 11f * scale, FontStyle.Italic, MutedText, draw);
        }

        y += 11f * scale;

        // Healing
        y = DrawWrapped(left, y, contentWidth, "HEALING", 11f * scale, FontStyle.Bold, Gold, draw);
        y += 1f * scale;
        y = DrawWrapped(left, y, contentWidth, FormatNumber(shownHealing), 35f * scale, FontStyle.Bold, StrongColor, draw);
        y += 2f * scale;
        y = DrawWrapped(left, y, contentWidth, "Health returned this turn, with item, dice, and effect bonuses", 13f * scale, FontStyle.Normal, TitleText, draw);
        y += 5f * scale;
        if (_preview != null && _preview.HealingLines.Count > 0)
        {
            for (int i = 0; i < _preview.HealingLines.Count; i++)
            {
                string line = _preview.HealingLines[i];
                Color lineColor = line.StartsWith("Not in total: ") ? WarningColor : BodyText;
                y = DrawWrapped(left, y, contentWidth, line, 11f * scale, FontStyle.Normal, lineColor, draw);
                y += 1f * scale;
            }
        }
        else
        {
            y = DrawWrapped(left, y, contentWidth, "No healing bonuses for this selection", 11f * scale, FontStyle.Italic, MutedText, draw);
        }

        y += 11f * scale;

        // Status effects
        y = DrawWrapped(left, y, contentWidth, "STATUS EFFECTS", 11f * scale, FontStyle.Bold, Gold, draw);
        y += 1f * scale;
        if (_preview != null && _preview.StatusLines.Count > 0)
        {
            for (int i = 0; i < _preview.StatusLines.Count; i++)
            {
                CombatPreview.StatusDisplayLine statusLine = _preview.StatusLines[i];
                Color statusColor = StatusColor(statusLine.Kind);
                FontStyle statusStyle = statusLine.Kind == CombatPreview.StatusLineKind.Neutral ? FontStyle.Normal : FontStyle.Bold;
                y = DrawWrapped(left, y, contentWidth, statusLine.Text, 11f * scale, statusStyle, statusColor, draw);
                y += 1f * scale;
            }
        }
        else
        {
            y = DrawWrapped(left, y, contentWidth, "Poison on Enemy: none", 11f * scale, FontStyle.Bold, PoisonColor, draw);
            y += 1f * scale;
            y = DrawWrapped(left, y, contentWidth, "Poison on Player: none", 11f * scale, FontStyle.Bold, PoisonColor, draw);
        }

        y += 4f * scale;
        y = DrawWrapped(left, y, contentWidth, "Status effects are applied to the Attack and Defense totals above", 10f * scale, FontStyle.Italic, MutedText, draw);
        y += 4f * scale;
        y = DrawWrapped(left, y, contentWidth, "Live preview with item bonuses · updates as you pick dice", 10f * scale, FontStyle.Normal, MutedText, draw);

        if (UpdateChecker.IsUpdateAvailable(out string updateVersion))
        {
            y += 4f * scale;
            y = DrawWrapped(left, y, contentWidth, $"Update available: v{updateVersion}", 11f * scale, FontStyle.Bold, Gold, draw);
            y = DrawWrapped(left, y, contentWidth, UpdateChecker.ReleasePageUrl, 10f * scale, FontStyle.Normal, WarningColor, draw);
        }

        y += 14f * scale;

        return y - panelY;
    }

    /// <summary>
    /// Draws a large total with an optional suffix in parentheses, for example
    /// "78 (+14)". The suffix uses the same font and size as the total.
    /// </summary>
    private static float DrawTotal(float x, float y, float width, string value, Color valueColor, string suffix, Color suffixColor, float fontSize, bool draw)
    {
        GUIStyle style = GUI.skin.label;
        ApplyStyle(style, fontSize, FontStyle.Bold, TextAnchor.MiddleLeft, valueColor, false);
        float valueWidth = style.CalcSize(new GUIContent(value)).x;
        float height = style.CalcHeight(new GUIContent(value), Mathf.Max(width, valueWidth));
        if (draw)
        {
            GUI.Label(new Rect(x, y, Mathf.Max(width, valueWidth), height), value, style);
            if (!string.IsNullOrEmpty(suffix))
            {
                DrawLabel(new Rect(x + valueWidth + 8f, y, width, height), suffix, fontSize, FontStyle.Bold, suffixColor, TextAnchor.MiddleLeft);
            }
        }

        return y + height;
    }

    private static float DrawWrapped(float x, float y, float width, string text, float fontSize, FontStyle fontStyle, Color color, bool draw)
    {
        if (string.IsNullOrEmpty(text))
        {
            text = " ";
        }

        GUIStyle style = GUI.skin.label;
        ApplyStyle(style, fontSize, fontStyle, TextAnchor.MiddleLeft, color, true);
        float height = style.CalcHeight(new GUIContent(text), width);
        if (draw)
        {
            GUI.Label(new Rect(x, y, width, height), text, style);
        }

        return y + height;
    }

    private void DrawResizeGrip(Rect panelRect, float scale)
    {
        // Corner mark made from text, so it needs no extra texture or style.
        float size = 22f * scale;
        DrawLabel(
            new Rect(panelRect.xMax - size - 5f * scale, panelRect.yMax - size - 5f * scale, size, size),
            "//", 11f * scale, FontStyle.Bold, BodyText, TextAnchor.LowerRight);
    }

    private static Color StatusColor(CombatPreview.StatusLineKind kind)
    {
        switch (kind)
        {
            case CombatPreview.StatusLineKind.Deadly:
                return DeadlyColor;
            case CombatPreview.StatusLineKind.Poison:
                return PoisonColor;
            case CombatPreview.StatusLineKind.Armored:
                return ArmoredColor;
            case CombatPreview.StatusLineKind.Strong:
                return StrongColor;
            default:
                return BodyText;
        }
    }

    private void LoadPanelLayout()
    {
        float savedWidth = ComboCalculatorPlugin.SavedWidth != null ? ComboCalculatorPlugin.SavedWidth.Value : -1f;
        float savedHeight = ComboCalculatorPlugin.SavedHeight != null ? ComboCalculatorPlugin.SavedHeight.Value : -1f;
        _panelWidth = savedWidth > 0f ? savedWidth : BaseWidth;
        _panelHeight = savedHeight;
    }

    private void InitializePosition(float scale, float width, float height)
    {
        float x = ComboCalculatorPlugin.SavedX.Value;
        float y = ComboCalculatorPlugin.SavedY.Value;

        if (x < 0f)
        {
            x = 22f * scale;
        }

        if (y < 0f)
        {
            y = 22f * scale;
        }

        _panelX = Mathf.Clamp(x, 0f, Mathf.Max(0f, Screen.width - width));
        _panelY = Mathf.Clamp(y, 0f, Mathf.Max(0f, Screen.height - height));
        _positionReady = true;
    }

    private static string StatusSignature(StatusEffectHandler handler)
    {
        if (handler == null)
        {
            return "";
        }

        try
        {
            Il2CppSystem.Collections.Generic.IReadOnlyList<StatusEffectInstance> active = handler.GetActiveStatusEffects();
            Il2CppSystem.Collections.Generic.ICollection<StatusEffectInstance> activeList = active != null
                ? active.TryCast<Il2CppSystem.Collections.Generic.ICollection<StatusEffectInstance>>()
                : null;
            if (activeList == null)
            {
                return "";
            }

            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < activeList.Count; i++)
            {
                StatusEffectInstance instance = active[i];
                if (instance == null || instance.definition == null)
                {
                    continue;
                }

                builder.Append((int)instance.definition.effectType).Append(':').Append(instance.instances).Append(';');
            }

            return builder.ToString();
        }
        catch
        {
            return "";
        }
    }

    private void ClampPanel(float width, float height)
    {
        _panelX = Mathf.Clamp(_panelX, 0f, Mathf.Max(0f, Screen.width - width));
        _panelY = Mathf.Clamp(_panelY, 0f, Mathf.Max(0f, Screen.height - height));
    }

    private void HandleDrag(float width, float height, float scale, float naturalHeight)
    {
        Event current = Event.current;
        if (current == null)
        {
            return;
        }

        EventType type = current.type;
        Vector2 mouse = current.mousePosition;
        Rect handleRect = new Rect(_panelX + width - ResizeHitSize * scale, _panelY + height - ResizeHitSize * scale, ResizeHitSize * scale, ResizeHitSize * scale);

        if (type == EventType.MouseDown && current.button == 0)
        {
            if (handleRect.Contains(mouse))
            {
                _resizing = true;
                _dragging = false;
                _resizeStartMouse = mouse;
                _resizeStartWidth = _panelWidth;
                _resizeStartHeight = height / scale;
                current.Use();
                return;
            }

            Rect headerRect = new Rect(_panelX, _panelY, width, DragHeaderHeight * scale);
            if (headerRect.Contains(mouse))
            {
                _dragging = true;
                _dragOffset = new Vector2(mouse.x - _panelX, mouse.y - _panelY);
                current.Use();
                return;
            }
        }

        if (_resizing)
        {
            if (type == EventType.MouseDrag)
            {
                float maxWidth = Mathf.Max(MinWidth, Screen.width / scale);
                _panelWidth = Mathf.Clamp(_resizeStartWidth + (mouse.x - _resizeStartMouse.x) / scale, MinWidth, maxWidth);
                _panelHeight = Mathf.Max(MinHeight, _resizeStartHeight + (mouse.y - _resizeStartMouse.y) / scale);
                float newWidth = _panelWidth * scale;
                float newHeight = Mathf.Max(_panelHeight * scale, naturalHeight);
                ClampPanel(newWidth, newHeight);
                current.Use();
            }
            else if (type == EventType.MouseUp && current.button == 0)
            {
                _resizing = false;
                ComboCalculatorPlugin.SavePanelLayout(_panelX, _panelY, _panelWidth, _panelHeight);
                current.Use();
            }

            return;
        }

        if (!_dragging)
        {
            return;
        }

        if (type == EventType.MouseDrag)
        {
            _panelX = mouse.x - _dragOffset.x;
            _panelY = mouse.y - _dragOffset.y;
            ClampPanel(width, height);
            current.Use();
        }
        else if (type == EventType.MouseUp && current.button == 0)
        {
            _panelX = mouse.x - _dragOffset.x;
            _panelY = mouse.y - _dragOffset.y;
            ClampPanel(width, height);
            _dragging = false;
            ComboCalculatorPlugin.SavePanelLayout(_panelX, _panelY, _panelWidth, _panelHeight);
            current.Use();
        }
    }

    private static void ApplyStyle(GUIStyle style, float fontSize, FontStyle fontStyle, TextAnchor alignment, Color color, bool wordWrap)
    {
        style.fontSize = Mathf.Max(8, Mathf.RoundToInt(fontSize));
        style.fontStyle = fontStyle;
        style.alignment = alignment;
        style.normal.textColor = color;
        style.wordWrap = wordWrap;
    }

    /// <summary>
    /// The game's IL2CPP build exposes built-in IMGUI skin styles reliably, but
    /// new GUIStyle objects do not draw text here. The game uses UGUI/TMP for its
    /// own UI, so changing the IMGUI label style does not affect game controls.
    /// Do not restore the old style values: IMGUI reads the style again after
    /// OnGUI returns.
    /// </summary>
    private static void DrawLabel(Rect rect, string text, float fontSize, FontStyle fontStyle, Color color, TextAnchor alignment)
    {
        GUIStyle style = GUI.skin.label;
        ApplyStyle(style, fontSize, fontStyle, alignment, color, false);
        GUI.Label(rect, text, style);
    }

    private void EnsurePanelStyle()
    {
        if (_panelStyle != null)
        {
            return;
        }

        GUIStyle baseBox = GUI.skin.box;
        _panelStyle = new GUIStyle();
        _panelStyle.normal.background = baseBox.normal.background;
        _panelStyle.border = baseBox.border;
        _panelStyle.padding = baseBox.padding;
    }

    private static string JoinCombos(IReadOnlyList<Combo> combos)
    {
        if (combos == null)
        {
            return "";
        }

        ICollection<Combo> collection = combos.TryCast<ICollection<Combo>>();
        if (collection == null || collection.Count == 0)
        {
            return "";
        }

        StringBuilder builder = new StringBuilder();
        int count = collection.Count;
        for (int i = 0; i < count; i++)
        {
            Combo combo = combos[i];
            if (combo == null)
            {
                continue;
            }

            string name;
            try
            {
                name = combo.ComboNameDisplay;
            }
            catch
            {
                name = null;
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                name = combo.comboName;
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            if (builder.Length > 0)
            {
                builder.Append(" + ");
            }

            builder.Append(name.Trim());
        }

        return builder.ToString();
    }

    private static string FormatNumber(int value)
    {
        return value.ToString("N0", CultureInfo.InvariantCulture);
    }
}
