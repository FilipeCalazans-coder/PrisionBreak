using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Telas das missoes: aba no menu inicial, lista na pausa e resumo no Game Over.
/// Reaproveita as caixas do menu. Criado em tempo de jogo pelo GameManager.
/// </summary>
public class MissionsUI : MonoBehaviour
{
    private static readonly string[] ControlRows = { "Controles_Pular", "Controles_Slide", "Controles_Atacar", "Controles_GroundPound" };
    private static readonly Color BarBack = new Color(0f, 0f, 0f, 0.35f);
    private static readonly Color BarFill = new Color(0.95f, 0.7f, 0.1f);
    private static readonly Color DoneColor = new Color(0.45f, 0.95f, 0.5f);
    private static readonly Color RewardColor = new Color(1f, 0.82f, 0.3f);
    private static readonly Color TabOff = new Color(0.62f, 0.62f, 0.66f);

    private class Row
    {
        public TextMeshProUGUI label;
        public TextMeshProUGUI value;
        public TextMeshProUGUI reward;
        public RectTransform fill;
    }

    private enum Kind { Menu, Pause, GameOver }

    private Kind kind;
    private TextMeshProUGUI style;
    private readonly List<Row> rows = new List<Row>();
    private readonly List<GameObject> controlObjects = new List<GameObject>();
    private readonly List<GameObject> missionObjects = new List<GameObject>();
    private const int ControlsPage = 0;
    private const int MissionsPage = 1;
    private const int CreditsTab = 2;

    private readonly List<Image> tabs = new List<Image>();
    private GameObject credits;
    private TextMeshProUGUI summary;

    #region CRIACAO

    /// <summary>Abas MISSOES e CREDITOS ao lado de CONTROLES, ocupando as mesmas linhas.</summary>
    public static void CreateMenu(GameObject menuPanel, Sprite coin)
    {
        Transform panel = menuPanel != null ? menuPanel.transform : null;
        RectTransform title = panel != null ? panel.Find("Controles_Titulo") as RectTransform : null;
        if (title == null || MissionManager.Instance == null) return;

        MissionsUI ui = menuPanel.AddComponent<MissionsUI>();
        ui.kind = Kind.Menu;
        ui.style = title.GetComponentInChildren<TextMeshProUGUI>(true);

        // Abas novas, copias do titulo dos controles
        RectTransform missions = CloneTab(title, "Missoes_Titulo", "MISSÕES", 1);
        RectTransform credits = CloneTab(title, "Creditos_Titulo", "CRÉDITOS", 2);
        ui.MakeTab(title, ControlsPage);
        ui.MakeTab(missions, MissionsPage);
        ui.MakeTab(credits, CreditsTab);

        for (int i = 0; i < ControlRows.Length; i++)
        {
            RectTransform control = panel.Find(ControlRows[i]) as RectTransform;
            if (control == null) continue;

            ui.controlObjects.Add(control.gameObject);

            RectTransform box = (RectTransform)Instantiate(control.gameObject, panel).transform;
            box.name = i < 3 ? "Missao_" + i : "Missao_Patente";
            box.SetSiblingIndex(control.GetSiblingIndex() + 1);
            foreach (Transform child in box) Destroy(child.gameObject);

            ui.missionObjects.Add(box.gameObject);
            ui.rows.Add(ui.BuildRow(box, coin, i < 3));
        }

        // Ocupa a altura das quatro linhas
        RectTransform first = panel.Find(ControlRows[0]) as RectTransform;
        RectTransform last = panel.Find(ControlRows[ControlRows.Length - 1]) as RectTransform;
        if (first != null && last != null)
        {
            ui.credits = CreditsPage.Create((RectTransform)panel, first.gameObject, ui.style, last.anchorMin.y, first.anchorMax.y);
        }

        ui.ShowTab(ScoreManager.Instance != null && ScoreManager.Instance.HighScoreDistance > 0 ? MissionsPage : ControlsPage);
        ui.Refresh();
    }

    /// <summary>Lista compacta abaixo da janela de pausa.</summary>
    public static void CreatePause(GameObject pausePanel, GameObject boxTemplate, TextMeshProUGUI style)
    {
        if (pausePanel == null || boxTemplate == null || MissionManager.Instance == null) return;

        MissionsUI ui = pausePanel.AddComponent<MissionsUI>();
        ui.kind = Kind.Pause;
        ui.style = style;

        RectTransform box = CloneBox(boxTemplate, pausePanel.transform, "Missoes", new Vector2(1060f, 138f), new Vector2(-60f, 12f));
        box.anchorMin = box.anchorMax = box.pivot = new Vector2(1f, 0f); // ao lado das caixas da HUD
        for (int i = 0; i < 3; i++)
        {
            float y = 40f - i * 40f;
            Row row = new Row();
            row.label = ui.AddText("Missao_" + i, box, new Vector2(0f, 0.5f), new Vector2(770f, 34f), new Vector2(28f, y), 18f, TextAlignmentOptions.Left);
            row.value = ui.AddText("Progresso_" + i, box, new Vector2(1f, 0.5f), new Vector2(230f, 34f), new Vector2(-28f, y), 18f, TextAlignmentOptions.Right);
            ui.rows.Add(row);
        }

        ui.Refresh();
    }

    /// <summary>Uma linha abaixo da janela de Game Over.</summary>
    public static void CreateGameOver(GameObject gameOverPanel, GameObject boxTemplate, TextMeshProUGUI style)
    {
        if (gameOverPanel == null || boxTemplate == null || MissionManager.Instance == null) return;

        MissionsUI ui = gameOverPanel.AddComponent<MissionsUI>();
        ui.kind = Kind.GameOver;
        ui.style = style;

        RectTransform box = CloneBox(boxTemplate, gameOverPanel.transform, "Missoes", new Vector2(1200f, 66f), new Vector2(0f, 10f));
        ui.summary = ui.AddText("Resumo", box, new Vector2(0.5f, 0.5f), new Vector2(1140f, 44f), Vector2.zero, 20f, TextAlignmentOptions.Center);
        ui.Refresh();
    }

    private static RectTransform CloneBox(GameObject template, Transform parent, string boxName, Vector2 size, Vector2 position)
    {
        RectTransform box = (RectTransform)Instantiate(template, parent).transform;
        box.name = boxName;
        box.gameObject.SetActive(true);
        foreach (Transform child in box) Destroy(child.gameObject);

        box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0f);
        box.sizeDelta = size;
        box.anchoredPosition = position;
        return box;
    }

    private static RectTransform CloneTab(RectTransform title, string tabName, string text, int position)
    {
        RectTransform tab = (RectTransform)Instantiate(title.gameObject, title.parent).transform;
        tab.name = tabName;
        tab.SetSiblingIndex(title.GetSiblingIndex() + position);
        tab.anchoredPosition = title.anchoredPosition + new Vector2((title.sizeDelta.x + 12f) * position, 0f);
        tab.GetComponentInChildren<TextMeshProUGUI>(true).text = text;
        return tab;
    }

    private void MakeTab(RectTransform tab, int page)
    {
        Image image = tab.GetComponent<Image>();
        image.raycastTarget = true;
        Button button = tab.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() =>
        {
            UISounds.PlayClick();
            ShowTab(page);
        });
        tabs.Add(image);
    }

    private Row BuildRow(RectTransform box, Sprite coin, bool isMission)
    {
        Row row = new Row();
        Vector2 left = new Vector2(0f, 0.5f);
        Vector2 right = new Vector2(1f, 0.5f);

        row.label = AddText("Texto", box, left, new Vector2(isMission ? 690f : 560f, 40f), new Vector2(28f, 6f), 20f, TextAlignmentOptions.Left);
        row.value = AddText("Progresso", box, right, new Vector2(isMission ? 190f : 540f, 40f), new Vector2(isMission ? -210f : -28f, 6f), 20f, TextAlignmentOptions.Right);

        if (isMission)
        {
            row.reward = AddText("Recompensa", box, right, new Vector2(110f, 40f), new Vector2(-28f, 6f), 20f, TextAlignmentOptions.Right);
            row.reward.color = RewardColor;
            if (coin != null)
            {
                Image icon = CreateRect("Moeda", box, right, new Vector2(30f, 38f), new Vector2(-146f, 6f)).gameObject.AddComponent<Image>();
                icon.sprite = coin;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
            }
        }

        // Barra de avanco na base da caixa
        RectTransform bar = CreateRect("Barra", box, new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
        bar.anchorMin = Vector2.zero;
        bar.anchorMax = new Vector2(1f, 0f);
        bar.pivot = new Vector2(0.5f, 0f);
        bar.offsetMin = new Vector2(28f, 12f);
        bar.offsetMax = new Vector2(-28f, 20f);
        AddColor(bar, BarBack);

        row.fill = CreateRect("Avanco", bar, Vector2.zero, Vector2.zero, Vector2.zero);
        row.fill.anchorMax = Vector2.one;
        row.fill.offsetMin = row.fill.offsetMax = Vector2.zero;
        AddColor(row.fill, BarFill);
        return row;
    }

    #endregion

    #region ATUALIZACAO

    private void OnEnable()
    {
        Refresh();
    }

    private void ShowTab(int page)
    {
        foreach (GameObject control in controlObjects) control.SetActive(page == ControlsPage);
        foreach (GameObject mission in missionObjects) mission.SetActive(page == MissionsPage);
        if (credits != null) credits.SetActive(page == CreditsTab);
        for (int i = 0; i < tabs.Count; i++) tabs[i].color = i == page ? Color.white : TabOff;
    }

    private void Refresh()
    {
        MissionManager manager = MissionManager.Instance;
        if (manager == null || style == null) return;

        if (kind == Kind.GameOver)
        {
            RefreshSummary(manager);
            return;
        }

        for (int i = 0; i < rows.Count; i++)
        {
            if (i < manager.Missions.Count) RefreshMission(rows[i], manager.Missions[i]);
            else RefreshRank(rows[i], manager);
        }
    }

    private static void RefreshMission(Row row, Mission mission)
    {
        row.label.text = mission.Description;
        row.label.color = mission.completed ? DoneColor : Color.white;
        row.value.text = mission.completed ? "FEITA!" : $"{mission.progress}/{mission.target}";
        row.value.color = mission.completed ? DoneColor : Color.white;
        if (row.reward != null) row.reward.text = mission.reward.ToString();
        SetFill(row, (float)mission.progress / Mathf.Max(1, mission.target));
    }

    private static void RefreshRank(Row row, MissionManager manager)
    {
        row.label.text = $"PATENTE: {manager.RankName}";
        row.label.color = RewardColor;

        int missing = manager.MissionsToNextRank;
        row.value.text = manager.NextRankName == null ? $"{manager.DoneCount} missões cumpridas"
            : $"{manager.NextRankName} em {missing} {(missing == 1 ? "missão" : "missões")}";
        SetFill(row, manager.RankProgress);
    }

    private static void SetFill(Row row, float amount)
    {
        if (row.fill != null) row.fill.anchorMax = new Vector2(Mathf.Clamp01(amount), 1f);
    }

    private void RefreshSummary(MissionManager manager)
    {
        Mission closest = manager.GetClosest();
        if (manager.CompletedThisRun > 0)
        {
            string plural = manager.CompletedThisRun > 1 ? "missões cumpridas" : "missão cumprida";
            summary.text = $"{manager.CompletedThisRun} {plural}!  +{manager.EarnedThisRun} moedas";
            summary.color = DoneColor;
        }
        else
        {
            summary.text = closest != null ? $"{closest.Description}: {closest.progress}/{closest.target}" : $"Missão: {manager.Missions[0].Description}";
            summary.color = Color.white;
        }
    }

    #endregion

    #region ELEMENTOS

    private static RectTransform CreateRect(string rectName, RectTransform parent, Vector2 anchor, Vector2 size, Vector2 position)
    {
        GameObject go = new GameObject(rectName, typeof(RectTransform));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(anchor.x, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return rect;
    }

    private static void AddColor(RectTransform rect, Color color)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }

    private TextMeshProUGUI AddText(string textName, RectTransform parent, Vector2 anchor, Vector2 size, Vector2 position,
        float fontSize, TextAlignmentOptions alignment)
    {
        TextMeshProUGUI text = CreateRect(textName, parent, anchor, size, position).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = style.font;
        text.fontSharedMaterial = style.fontSharedMaterial;
        // Sem isto, o TMP criado em painel inativo descarta estes ajustes ao acordar
        text.fontSize = fontSize;
        text.enableAutoSizing = true;
        text.fontSizeMin = 10f;
        text.fontSizeMax = fontSize;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }

    #endregion
}
