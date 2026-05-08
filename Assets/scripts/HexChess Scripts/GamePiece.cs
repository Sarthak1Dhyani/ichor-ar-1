using UnityEngine;

/// <summary>
/// Represents a single live piece on the board.
/// Shows a floating HP number that updates when damage is taken.
/// </summary>
public class GamePiece : MonoBehaviour
{
    // ── Identity ───────────────────────────────────────────────
    [Header("Identity")]
    public PieceData   data;
    public PlayerOwner owner;
    public int         pieceIndex;

    // ── Runtime state ──────────────────────────────────────────
    [SerializeField] private int _currentHP;
    private Vector3Int _cell;

    // ── Turn state ─────────────────────────────────────────────
    private bool _hasMoved;
    private bool _hasAttacked;

    // ── Visuals ────────────────────────────────────────────────
    [Header("Visuals")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private SpriteRenderer selectionRing;

    private TextMesh _hpText;

    private static readonly Color P1Color     = new Color(0.25f, 0.50f, 1.00f);
    private static readonly Color P2Color     = new Color(1.00f, 0.30f, 0.30f);
    private static readonly Color SelectColor = new Color(1.00f, 1.00f, 0.00f, 0.5f);

    // ── Properties ─────────────────────────────────────────────
    public int        CurrentHP   => _currentHP;
    public bool       IsAlive     => _currentHP > 0;
    public Vector3Int Cell        => _cell;
    public bool       HasMoved    => _hasMoved;
    public bool       HasAttacked => _hasAttacked;
    public PieceClass PieceClass  => data.pieceClass;

    // ───────────────────────────────────────────────────────────
    // Initialisation
    // ───────────────────────────────────────────────────────────
    public void Initialise(PieceData pieceData, PlayerOwner pieceOwner,
                           int index, Vector3Int startCell)
    {
        data         = pieceData;
        owner        = pieceOwner;
        pieceIndex   = index;
        _currentHP   = pieceData.maxHP;
        _hasMoved    = false;
        _hasAttacked = false;

        PlaceOnCell(startCell);
        BuildPlaceholderVisuals();
        BuildHPText();
    }

    // ───────────────────────────────────────────────────────────
    // Visuals
    // ───────────────────────────────────────────────────────────
    private void BuildPlaceholderVisuals()
    {
        if (spriteRenderer == null)
        {
            spriteRenderer              = gameObject.AddComponent<SpriteRenderer>();
            spriteRenderer.sortingOrder = 2;
        }

        spriteRenderer.sprite = data.sprite != null
            ? data.sprite
            : CreateCircleSprite(64, 28);

        spriteRenderer.color = owner == PlayerOwner.Player1 ? P1Color : P2Color;
        transform.localScale = Vector3.one * 0.6f;

        // Class label (only for placeholder circle)
        if (data.sprite == null)
        {
            GameObject labelObj = new GameObject("ClassLabel");
            labelObj.transform.SetParent(transform);
            labelObj.transform.localPosition = new Vector3(0, 0, -0.1f);
            labelObj.transform.localScale    = Vector3.one;
            TextMesh tm      = labelObj.AddComponent<TextMesh>();
            tm.text          = GetClassLetter();
            tm.fontSize      = 28;
            tm.fontStyle     = FontStyle.Bold;
            tm.anchor        = TextAnchor.MiddleCenter;
            tm.alignment     = TextAlignment.Center;
            tm.color         = Color.white;
            tm.characterSize = 0.12f;
            MeshRenderer mr  = labelObj.GetComponent<MeshRenderer>();
            if (mr != null) mr.sortingOrder = 3;
        }

        // Selection ring
        if (selectionRing == null)
        {
            GameObject ringObj = new GameObject("SelectionRing");
            ringObj.transform.SetParent(transform);
            ringObj.transform.localPosition = new Vector3(0, 0, 0.05f);
            ringObj.transform.localScale    = Vector3.one * 1.3f;
            selectionRing               = ringObj.AddComponent<SpriteRenderer>();
            selectionRing.sprite        = CreateCircleSprite(64, 32);
            selectionRing.color         = SelectColor;
            selectionRing.sortingOrder  = 1;
        }

        selectionRing.gameObject.SetActive(false);
    }

    /// <summary>Creates the floating HP number shown below the piece.</summary>
    private void BuildHPText()
    {
        GameObject hpObj = new GameObject("HPText");
        hpObj.transform.SetParent(transform);
        // Position below the piece in local space
        hpObj.transform.localPosition = new Vector3(0f, -1.6f, -0.2f);
        hpObj.transform.localScale    = Vector3.one;

        _hpText               = hpObj.AddComponent<TextMesh>();
        _hpText.fontSize      = 28;
        _hpText.fontStyle     = FontStyle.Bold;
        _hpText.anchor        = TextAnchor.MiddleCenter;
        _hpText.alignment     = TextAlignment.Center;
        _hpText.color         = Color.white;
        _hpText.characterSize = 0.4f;

        MeshRenderer mr = hpObj.GetComponent<MeshRenderer>();
        if (mr != null) mr.sortingOrder = 4;

        RefreshHPText();
    }

    private void RefreshHPText()
    {
        if (_hpText == null) return;
        _hpText.text  = _currentHP.ToString();
        // Color shifts toward red as HP drops
        float pct     = (float)_currentHP / data.maxHP;
        _hpText.color = Color.Lerp(Color.red, Color.white, pct);
    }

    private Sprite CreateCircleSprite(int texSize, int radius)
    {
        Texture2D tex    = new Texture2D(texSize, texSize, TextureFormat.RGBA32, false);
        Color[]   pixels = new Color[texSize * texSize];
        Vector2   center = new Vector2(texSize / 2f, texSize / 2f);

        for (int y = 0; y < texSize; y++)
            for (int x = 0; x < texSize; x++)
                pixels[y * texSize + x] = Vector2.Distance(new Vector2(x, y), center) <= radius
                    ? Color.white : Color.clear;

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, texSize, texSize),
            new Vector2(0.5f, 0.5f), texSize);
    }

    private string GetClassLetter()
    {
        switch (data.pieceClass)
        {
            case PieceClass.Tank:      return "T";
            case PieceClass.Swordsman: return "S";
            case PieceClass.Archer:    return "A";
            default:                   return "?";
        }
    }

    // ───────────────────────────────────────────────────────────
    // Movement
    // ───────────────────────────────────────────────────────────
    public void PlaceOnCell(Vector3Int cell)
    {
        _cell = cell;
        if (HexGrid.Instance != null)
        {
            Vector3 worldPos = HexGrid.Instance.CellToWorld(cell);
            worldPos.z       = -1f;
            transform.position = worldPos;
        }
    }

    public void ConsumeMove()   => _hasMoved    = true;
    public void ConsumeAttack() => _hasAttacked = true;

    public void ResetTurnState()
    {
        _hasMoved    = false;
        _hasAttacked = false;
    }

    // ───────────────────────────────────────────────────────────
    // Combat
    // ───────────────────────────────────────────────────────────
    public bool TakeDamage(int amount)
    {
        _currentHP = Mathf.Max(0, _currentHP - amount);
        RefreshHPText();

        if (GameUI.Instance != null)
            GameUI.Instance.NotifyHPChanged(this);

        if (_currentHP <= 0) { Die(); return true; }
        return false;
    }

    private void Die()
    {
        if (GameUI.Instance != null)
            GameUI.Instance.NotifyPieceDied(this);
        gameObject.SetActive(false);
    }

    // ───────────────────────────────────────────────────────────
    // Selection
    // ───────────────────────────────────────────────────────────
    public void SetSelected(bool selected)
    {
        if (selectionRing != null)
            selectionRing.gameObject.SetActive(selected);
    }

    // ───────────────────────────────────────────────────────────
    // Attack target resolution
    // ───────────────────────────────────────────────────────────
    public AttackResult GetAttackTargets(int dirIndex)
    {
        var grid   = HexGrid.Instance;
        var result = new AttackResult();

        switch (data.pieceClass)
        {
            case PieceClass.Swordsman:
                Vector3Int hex1 = grid.GetCellInDirection(_cell, dirIndex, 1);
                Vector3Int hex2 = grid.GetCellInDirection(_cell, dirIndex, 2);
                if (hex1 != Vector3Int.back) result.targets.Add(hex1);
                if (hex2 != Vector3Int.back) result.targets.Add(hex2);
                break;

            case PieceClass.Tank:
                result.targets.AddRange(grid.GetNeighbours(_cell));
                break;

            case PieceClass.Archer:
                Vector3Int hex3 = grid.GetCellInDirection(_cell, dirIndex, 3);
                if (hex3 != Vector3Int.back) result.targets.Add(hex3);
                break;
        }

        return result;
    }

    public System.Collections.Generic.List<int> GetValidAttackDirections()
    {
        var validDirs = new System.Collections.Generic.List<int>();
        for (int dir = 0; dir < 6; dir++)
            if (GetAttackTargets(dir).targets.Count > 0)
                validDirs.Add(dir);
        return validDirs;
    }
}

[System.Serializable]
public class AttackResult
{
    public System.Collections.Generic.List<Vector3Int> targets
        = new System.Collections.Generic.List<Vector3Int>();
}