// Licensed under the repository's Business Source License 1.1. See LICENSE.
namespace Kirin_Tool.Services;

public static class ChipCapabilities
{
    public const string Kirin9000 = "hisi9000";

    /// <summary>What the CPU dropdown reports while nothing is selected (the default state).</summary>
    public const string Unselected = "none";
    public const string UnsupportedNotice = "Unsupported for kirin 9000";
    public const string SelectCpuNotice = "Please select a CPU model first.";
    public const string UnknownChipNotice = "Unknown chipset: no capability is granted";

    /// <summary>
    /// Debt D-17 / audit H45: the matrix used to be "anything that is not kirin9000 may do
    /// everything", so a typo (or a chip the loader table does not know) silently unlocked every
    /// write path. The allow-list is now explicit and shares its single source of truth with the
    /// BootROM loader table (<see cref="FirmwareUnlocker.CpuAddresses"/>) - a chip with no loader
    /// entry cannot have a working write path anyway.
    /// </summary>
    public static bool IsKnownChip(string? chip)
    {
        if (string.IsNullOrWhiteSpace(chip)) return false;
        string name = chip!.Trim();
        if (string.Equals(name, Kirin9000, System.StringComparison.OrdinalIgnoreCase)) return true;
        foreach (string known in FirmwareUnlocker.CpuAddresses.Keys)
        {
            if (string.Equals(name, known, System.StringComparison.OrdinalIgnoreCase)) return true;
        }

        return false;
    }

    /// <summary>True when the dropdown has no CPU selected ("none"), which is not an unknown chip.</summary>
    public static bool IsUnselected(string? chip) =>
        string.Equals(chip?.Trim(), Unselected, System.StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Operations that do not depend on a loader entry: pure fastboot reads, OEMInfo conversion,
    /// the XML partition-set flash, the plain reboot and the USB-Update reboot. None of them
    /// consults <see cref="FirmwareUnlocker.CpuAddresses"/> (the only caller is
    /// <c>MainWindow.HandleUnlockFastboot</c>), so they stay available with no CPU selected —
    /// before D-17 an unselected CPU allowed everything, and closing these would break the
    /// default unselected state instead of only the writes that need a known SoC
    /// (upstream review of PR #5).
    /// Everything else (frp-remove, write-sn, enable-downgrade, unlock-fastboot,
    /// unlock-bootloader, sw-testpoint-*) rewrites loader- or SoC-specific state and stays closed.
    /// </summary>
    private static bool IsChipAgnostic(string operation) =>
        operation is "read-info" or "read-sn" or "read-psid" or "reboot-usb-update"
            or "full-ota" or "convert-oem" or "dump-partitions" or "flash-xml" or "reboot";

    public static bool Allows(string chip, string operation)
    {
        // "none" is the unselected default, not a typo: the chip-agnostic actions must keep
        // working there (upstream review of PR #5), while every write path stays closed.
        if (IsUnselected(chip)) return IsChipAgnostic(operation);

        // Unknown chip: nothing is granted (previously: everything was).
        if (!IsKnownChip(chip)) return false;

        return chip != Kirin9000 ||
            operation is "read-info" or "read-sn" or "read-psid" or "reboot-usb-update";
    }

    /// <summary>The notice text a surface should show for the given chip (null when the chip is known).</summary>
    public static string? NoticeFor(string? chip) =>
        IsKnownChip(chip) || IsUnselected(chip) ? null : UnknownChipNotice;
}

public record RescueImageTarget(string Image, string Target);
public static class RescuePartitionPlan
{
    public static IReadOnlyList<RescueImageTarget> ForChip(string chip) => chip == ChipCapabilities.Kirin9000
        ? [new("ERECOVERY", "rescue_recovery"), new("ERECOVERY_RAMDISK", "rescue_recovery_ramdisk"), new("ERECOVERY_VENDOR", "rescue_recovery_vendor")]
        : [new("ERECOVERY_KERNEL", "rescue_recovery_kernel"), new("ERECOVERY_RAMDISK", "rescue_recovery_ramdisk"), new("ERECOVERY_VENDOR", "rescue_recovery_vendor")];
}
