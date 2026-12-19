using UnityEngine;

// Attached to the stone Tsukubai basins as a secondary water refill point.
// Holding E with the Watering Can adds a couple of charges, then the basin needs
// a cooldown to fill back up. The water inside dips and rises back in sync with it.
public class WaterSourceConnector : InteractableBase
{
    [Header("Refill")]
    [SerializeField] private int chargesPerDraw = 2;
    [SerializeField] private float cooldownSeconds = 20f;

    [Header("Prompts")]
    [SerializeField] private string refillPrompt = "Hold {key} to draw water";
    [SerializeField] private string canFullPrompt = "Watering Can is already full";
    [SerializeField] private string refillingPrompt = "Basin refilling… ({0}s)";

    [Header("Water Visual")]
    [Tooltip("Left empty, the child renderer using the water material is found automatically.")]
    [SerializeField] private Renderer waterRenderer;
    [SerializeField] private float dipDepth = 0.035f;
    [SerializeField] private Color drainedColor = new Color(0.32f, 0.42f, 0.46f, 0.3f);

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private float cooldownEndTime;
    private Vector3 waterRestPosition;
    private Color waterFullColor = Color.white;
    private MaterialPropertyBlock block;
    private float shownLevel = 1f;

    private bool IsRefilling => Time.time < cooldownEndTime;
    private float SecondsLeft => Mathf.Max(0f, cooldownEndTime - Time.time);

    private void Awake()
    {
        if (waterRenderer == null) waterRenderer = FindWaterRenderer();
        if (waterRenderer == null) return;

        block = new MaterialPropertyBlock();
        waterRestPosition = waterRenderer.transform.localPosition;

        // The water material is shared with the courtyard pond, so read its colour
        // here but only ever tint this basin through a property block.
        Material mat = waterRenderer.sharedMaterial;
        if (mat != null && mat.HasProperty(BaseColorId)) waterFullColor = mat.GetColor(BaseColorId);
    }

    private void OnValidate()
    {
        chargesPerDraw = Mathf.Max(1, chargesPerDraw);
        cooldownSeconds = Mathf.Max(0f, cooldownSeconds);
        dipDepth = Mathf.Max(0f, dipDepth);
    }

    private void Update()
    {
        if (waterRenderer == null) return;

        // 0 right after drawing, back to 1 when the cooldown ends.
        float level = cooldownSeconds > 0f ? 1f - SecondsLeft / cooldownSeconds : 1f;
        if (Mathf.Approximately(level, shownLevel)) return;

        shownLevel = level;
        ApplyWaterLevel(level);
    }

    protected override bool IsActionAvailable() => !IsRefilling;
    protected override ToolType GetRequiredTool() => ToolType.WateringCan;
    protected override string GetPromptText() => refillPrompt;

    public override bool CanInteract(PlayerInteractor interactor)
    {
        if (!base.CanInteract(interactor)) return false;
        WateringCanTank tank = interactor.GetComponent<WateringCanTank>();
        return tank != null && !tank.IsFull;
    }

    // PlayerInteractor asks for the prompt every frame, so the countdown stays live.
    public override string GetPrompt(PlayerInteractor interactor)
    {
        if (interactor.ToolHolder == null || interactor.ToolHolder.CurrentType != ToolType.WateringCan)
            return interactor.ToolHolder != null
                ? interactor.ToolHolder.GetToolHint(ToolType.WateringCan)
                : "Equip Watering Can";

        if (IsRefilling) return string.Format(refillingPrompt, Mathf.CeilToInt(SecondsLeft));

        WateringCanTank tank = interactor.GetComponent<WateringCanTank>();
        if (tank != null && tank.IsFull) return canFullPrompt;

        return refillPrompt.Replace("{key}", InteractKey.ToString());
    }

    protected override bool OnInteract(PlayerInteractor interactor)
    {
        WateringCanTank tank = interactor.GetComponent<WateringCanTank>();
        if (tank == null || tank.IsFull || IsRefilling) return false;

        // SetCharges clamps to the can's max, so a 4/5 can only gets +1.
        tank.SetCharges(tank.CurrentCharges + chargesPerDraw);
        cooldownEndTime = Time.time + cooldownSeconds;
        return true;
    }

    private void ApplyWaterLevel(float level)
    {
        waterRenderer.transform.localPosition = waterRestPosition + Vector3.down * (dipDepth * (1f - level));

        if (level >= 1f)
        {
            // Full again: drop the override so the basin looks exactly like before.
            waterRenderer.SetPropertyBlock(null);
            return;
        }

        waterRenderer.GetPropertyBlock(block);
        block.SetColor(BaseColorId, Color.Lerp(drainedColor, waterFullColor, level));
        waterRenderer.SetPropertyBlock(block);
    }

    private Renderer FindWaterRenderer()
    {
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            Material mat = r.sharedMaterial;
            if (r.name.Contains("Water") || (mat != null && mat.name.Contains("Water")))
                return r;
        }
        return null;
    }
}
