using Pressbrake.Contracts.Dto;
using static Pressbrake.Contracts.Transport.Smc606RegisterMap;

namespace Pressbrake.Transport.Smc606Modbus;

/// <summary>
/// Optional multi-slot axis mask and ram-topology configuration for
/// <see cref="VirtualPlcStateEngine"/> and <see cref="VirtualPlcModbusTwin"/>.
/// Defaults preserve the 7-axis dual-screw baseline (0x7Fu, DualScrewMode=true).
/// </summary>
public sealed record VirtualPlcVariantConfig
{
    public const uint ValidSlotsMask = (1u << SlotCount) - 1u;
    public const uint Mask3AxisSingleY = (1u << SlotIndexY1) | (1u << SlotIndexX) | (1u << SlotIndexR);
    public const uint Mask5Axis = (1u << SlotIndexY1) | (1u << SlotIndexY2)
        | (1u << SlotIndexX) | (1u << SlotIndexR) | (1u << SlotIndexCrown);
    public const uint DefaultEnabledSlotsMask = 0x7Fu;
    public const uint Mask8Axis = DefaultEnabledSlotsMask | (1u << SlotIndexX2) | (1u << SlotIndexR2);
    public const uint Mask12Axis = 0x0FFFu;

    public VirtualPlcVariantConfig(
        uint enabledSlotsMask = DefaultEnabledSlotsMask,
        bool dualScrewMode = true,
        bool linearScaleActive = true)
    {
        if ((enabledSlotsMask & ~ValidSlotsMask) != 0u)
            throw new ArgumentOutOfRangeException(
                nameof(enabledSlotsMask), enabledSlotsMask, "EnabledSlotsMask may only set bits 0..15.");
        if ((enabledSlotsMask & (1u << SlotIndexY1)) == 0u)
            throw new ArgumentException("Slot 0 (Y1) must always be enabled.", nameof(enabledSlotsMask));

        bool hasY2 = (enabledSlotsMask & (1u << SlotIndexY2)) != 0u;
        if (dualScrewMode && !hasY2)
            throw new ArgumentException(
                "DualScrewMode requires slot 1 (Y2) enabled in EnabledSlotsMask.", nameof(enabledSlotsMask));
        if (!dualScrewMode && hasY2)
            throw new ArgumentException(
                "SingleScrewY (DualScrewMode=false) must not enable slot 1 (Y2).", nameof(enabledSlotsMask));

        EnabledSlotsMask = enabledSlotsMask;
        DualScrewMode = dualScrewMode;
        LinearScaleActive = linearScaleActive;
    }

    public uint EnabledSlotsMask { get; }
    public bool DualScrewMode { get; }
    public bool LinearScaleActive { get; }

    public static VirtualPlcVariantConfig Default7Axis { get; } = new();
    public static VirtualPlcVariantConfig Preset3AxisSingleY { get; } = new(Mask3AxisSingleY, dualScrewMode: false);
    public static VirtualPlcVariantConfig Preset5Axis { get; } = new(Mask5Axis, dualScrewMode: true);
    public static VirtualPlcVariantConfig Preset8Axis { get; } = new(Mask8Axis, dualScrewMode: true);
    public static VirtualPlcVariantConfig Preset12Axis { get; } = new(Mask12Axis, dualScrewMode: true);

    public bool IsSlotEnabled(int slotIndex)
        => slotIndex is >= 0 and < SlotCount && ((EnabledSlotsMask >> slotIndex) & 1u) != 0u;

    public static VirtualPlcVariantConfig FromProfile(MachineProfileKind profile)
        => profile == MachineProfileKind.SingleY
            ? new(DefaultEnabledSlotsMask & ~(1u << SlotIndexY2), dualScrewMode: false)
            : Default7Axis;
}
