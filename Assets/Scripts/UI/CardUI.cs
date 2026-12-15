using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CardUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private TMP_Text rankText;
    [SerializeField] private TMP_Text suitText;
    [SerializeField] private GameObject cardBackOverlay;
    [SerializeField] private GameObject selectedBorder;
    [SerializeField] private Button cardButton;

    [Header("Visual Settings")]
    [SerializeField] private Color redSuitColor = new Color(0.85f, 0.12f, 0.15f, 1f);
    [SerializeField] private Color blackSuitColor = new Color(0.10f, 0.10f, 0.12f, 1f);
    [SerializeField] private Color inkedBgColor = new Color(0.10f, 0.08f, 0.14f, 1f);
    [SerializeField] private Color inkedTextColor = new Color(0.82f, 0.72f, 0.98f, 1f);
    [SerializeField] private Color lockedBgColor = new Color(0.92f, 0.84f, 1.0f, 1f);
    [SerializeField] private Color tempCopyBgColor = new Color(0.86f, 0.96f, 1.0f, 1f);
    [SerializeField] private Color removedBgColor = new Color(0.22f, 0.22f, 0.25f, 0.55f);
    [SerializeField] private Color removedTextColor = new Color(0.70f, 0.70f, 0.74f, 0.85f);
    [SerializeField] private float selectedOffsetY = 20f;

    public event Action<CardUI> OnCardClicked;

    public Card CurrentCard { get; private set; }
    public bool IsFaceUp { get; private set; }
    public bool IsSelected => isSelected;
    public bool IsInked { get; private set; }
    public bool IsLocked { get; private set; }
    public bool IsTemporaryCopy { get; private set; }
    public bool IsRemoved { get; private set; }

    private RectTransform rectTransform;
    private Image cardBgImage;
    private Image backOverlayImage;
    private Color defaultCardBgColor = Color.white;
    private Color defaultBackOverlayColor = new Color(0.28f, 0.52f, 0f, 1f);
    private bool colorsCached;
    private bool isSelected;
    private float appliedOffsetY;

    private void Awake()
    {
        CacheComponents();

        if (cardButton != null)
        {
            cardButton.onClick.AddListener(HandleCardClicked);
        }

        if (selectedBorder != null)
        {
            selectedBorder.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (cardButton != null)
        {
            cardButton.onClick.RemoveListener(HandleCardClicked);
        }
    }

    private void CacheComponents()
    {
        if (rectTransform == null)
        {
            rectTransform = GetComponent<RectTransform>();
        }

        if (colorsCached)
        {
            return;
        }

        cardBgImage = GetComponent<Image>();
        if (cardBgImage != null)
        {
            defaultCardBgColor = cardBgImage.color;
        }

        if (cardBackOverlay != null)
        {
            backOverlayImage = cardBackOverlay.GetComponent<Image>();
            if (backOverlayImage != null)
            {
                defaultBackOverlayColor = backOverlayImage.color;
            }
        }

        colorsCached = true;
    }

    /// <summary>
    /// 初始化卡片顯示資料，並重設墨汁、追視鎖定、臨時複製與剪除狀態。
    /// </summary>
    public void Setup(Card card, bool faceUp)
    {
        CacheComponents();

        CurrentCard = card;
        IsFaceUp = faceUp;
        IsInked = false;
        IsLocked = false;
        IsTemporaryCopy = false;
        IsRemoved = false;

        SetSelected(false);
        RefreshVisuals();
    }

    /// <summary>
    /// 設定卡片為正面朝上或背面覆蓋。
    /// </summary>
    public void SetFaceUp(bool faceUp)
    {
        CacheComponents();
        IsFaceUp = faceUp;
        RefreshVisuals();
    }

    /// <summary>
    /// 設定墨汁遮蓋狀態（隱藏真實點數花色，顯示墨汁白模提示）。
    /// </summary>
    public void SetInked(bool inked)
    {
        CacheComponents();
        IsInked = inked;
        RefreshVisuals();
    }

    /// <summary>
    /// 設定追視鎖定狀態（顯示鎖定提示且禁止道具修改）。
    /// </summary>
    public void SetLocked(bool locked)
    {
        CacheComponents();
        IsLocked = locked;
        RefreshVisuals();
    }

    /// <summary>
    /// 標記是否為拓印紙產生的臨時複製牌。
    /// </summary>
    public void SetTemporaryCopy(bool isTemp)
    {
        CacheComponents();
        IsTemporaryCopy = isTemp;
        RefreshVisuals();
    }

    /// <summary>
    /// 標記是否已被碎牌剪移除（保留版面格位但顯示為已棄）。
    /// </summary>
    public void SetRemoved(bool removed)
    {
        CacheComponents();
        IsRemoved = removed;
        if (removed)
        {
            CurrentCard = null;
            IsInked = false;
            IsLocked = false;
            IsTemporaryCopy = false;
            SetSelected(false);
        }

        RefreshVisuals();
    }

    /// <summary>
    /// 設定卡片選取狀態：開關選取框並微幅向上位移（取消時復原）。
    /// </summary>
    public void SetSelected(bool selected)
    {
        if (selectedBorder != null)
        {
            selectedBorder.SetActive(selected);
        }

        if (isSelected == selected)
        {
            return;
        }

        isSelected = selected;
        CacheComponents();

        if (rectTransform == null)
        {
            return;
        }

        if (selected)
        {
            rectTransform.anchoredPosition += new Vector2(0f, selectedOffsetY);
            appliedOffsetY = selectedOffsetY;
        }
        else if (!Mathf.Approximately(appliedOffsetY, 0f))
        {
            rectTransform.anchoredPosition -= new Vector2(0f, appliedOffsetY);
            appliedOffsetY = 0f;
        }
    }

    /// <summary>
    /// 控制此卡片按鈕是否可點擊。
    /// </summary>
    public void SetInteractable(bool interactable)
    {
        if (cardButton != null)
        {
            cardButton.interactable = interactable;
        }
    }

    private void RefreshVisuals()
    {
        // 1. 已被碎牌剪移除
        if (IsRemoved)
        {
            if (cardBackOverlay != null)
            {
                cardBackOverlay.SetActive(false);
            }

            if (cardBgImage != null)
            {
                cardBgImage.color = removedBgColor;
            }

            if (rankText != null)
            {
                rankText.text = "剪";
                rankText.color = removedTextColor;
            }

            if (suitText != null)
            {
                suitText.text = "✕";
                suitText.color = removedTextColor;
            }

            return;
        }

        // 2. 蓋牌（例如 Boss 未公開手牌）
        if (!IsFaceUp)
        {
            if (cardBgImage != null)
            {
                cardBgImage.color = defaultCardBgColor;
            }

            if (backOverlayImage != null)
            {
                backOverlayImage.color = defaultBackOverlayColor;
            }

            if (cardBackOverlay != null)
            {
                cardBackOverlay.SetActive(true);
            }

            return;
        }

        // 3. 墨汁遮蓋（隱藏真實點數花色，顯示黑墨底 + 「墨」字提示）
        if (IsInked)
        {
            if (cardBackOverlay != null)
            {
                cardBackOverlay.SetActive(false);
            }

            if (cardBgImage != null)
            {
                cardBgImage.color = inkedBgColor;
            }

            if (rankText != null)
            {
                rankText.text = "墨";
                rankText.color = inkedTextColor;
            }

            if (suitText != null)
            {
                suitText.text = "?";
                suitText.color = inkedTextColor;
            }

            return;
        }

        // 4. 正常翻開（含追視鎖定／拓印臨時牌白模提示）
        if (cardBackOverlay != null)
        {
            cardBackOverlay.SetActive(false);
        }

        if (cardBgImage != null)
        {
            if (IsLocked)
            {
                cardBgImage.color = lockedBgColor;
            }
            else if (IsTemporaryCopy)
            {
                cardBgImage.color = tempCopyBgColor;
            }
            else
            {
                cardBgImage.color = defaultCardBgColor;
            }
        }

        if (CurrentCard != null)
        {
            Color textColor = CurrentCard.IsRed ? redSuitColor : blackSuitColor;

            if (rankText != null)
            {
                string suffix = IsLocked ? "鎖" : (IsTemporaryCopy ? "複" : string.Empty);
                rankText.text = CurrentCard.GetRankString() + suffix;
                rankText.color = textColor;
            }

            if (suitText != null)
            {
                suitText.text = CurrentCard.GetSuitSymbol();
                suitText.color = textColor;
            }
        }
        else
        {
            if (rankText != null)
            {
                rankText.text = string.Empty;
            }

            if (suitText != null)
            {
                suitText.text = string.Empty;
            }
        }
    }

    private void HandleCardClicked()
    {
        OnCardClicked?.Invoke(this);
    }
}
