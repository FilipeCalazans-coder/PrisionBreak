using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Mostra na HUD, abaixo dos coracoes, os poderes ativos com a barra de tempo de cada um.
/// Criado em tempo de jogo pelo ScoreManager.
/// </summary>
public class PowerUpUI : MonoBehaviour
{
    private const float IconSize = 56f;
    private const float SlotWidth = 76f;

    private class Slot
    {
        public PowerUpType type;
        public RectTransform root;
        public Image icon;
        public RectTransform fill;
        public GameObject bar;
    }

    private readonly List<Slot> slots = new List<Slot>();

    public static PowerUpUI Create(RectTransform hud)
    {
        GameObject go = new GameObject("Poderes", typeof(RectTransform));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(hud, false);
        rect.SetAsFirstSibling(); // atras do menu de pausa
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(64f, -124f);
        rect.sizeDelta = new Vector2(SlotWidth * 3f, 80f);

        return go.AddComponent<PowerUpUI>();
    }

    private void Update()
    {
        if (PowerUpManager.Instance == null) return;
        if (slots.Count == 0) BuildSlots();

        int visible = 0;
        foreach (Slot slot in slots)
        {
            float remaining = PowerUpManager.Instance.GetRemaining(slot.type);
            bool active = remaining > 0f;
            if (slot.root.gameObject.activeSelf != active) slot.root.gameObject.SetActive(active);
            if (!active) continue;

            slot.root.anchoredPosition = new Vector2(visible * SlotWidth, 0f);
            slot.fill.sizeDelta = new Vector2(IconSize * remaining, 8f);
            visible++;
        }
    }

    private void BuildSlots()
    {
        foreach (PowerUpType type in new[] { PowerUpType.Shield, PowerUpType.Magnet, PowerUpType.Fury, PowerUpType.Disguise, PowerUpType.IronBall, PowerUpType.Cart, PowerUpType.Clock, PowerUpType.Riot })
        {
            Slot slot = new Slot { type = type };
            slot.root = CreateRect("Slot_" + type, (RectTransform)transform, new Vector2(IconSize, 76f), Vector2.zero);

            slot.icon = CreateRect("Icone", slot.root, new Vector2(IconSize, IconSize), Vector2.zero).gameObject.AddComponent<Image>();
            slot.icon.sprite = PowerUpArt.GetIcon(type, PowerUpManager.Instance.Settings);
            slot.icon.preserveAspect = true;
            slot.icon.raycastTarget = false;

            RectTransform bar = CreateRect("Barra", slot.root, new Vector2(IconSize, 8f), new Vector2(0f, -62f));
            AddColor(bar, new Color(0.1f, 0.1f, 0.16f, 0.85f));
            slot.bar = bar.gameObject;

            // O escudo nao tem tempo: a barra mostra os golpes restantes, se houver mais de um
            slot.bar.SetActive(type != PowerUpType.Shield || PowerUpManager.Instance.MaxShieldCharges > 1);

            slot.fill = CreateRect("Tempo", bar, new Vector2(IconSize, 8f), Vector2.zero);
            AddColor(slot.fill, PowerUpArt.GetColor(type));

            slot.root.gameObject.SetActive(false);
            slots.Add(slot);
        }
    }

    private static RectTransform CreateRect(string rectName, RectTransform parent, Vector2 size, Vector2 position)
    {
        GameObject go = new GameObject(rectName, typeof(RectTransform));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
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
}
