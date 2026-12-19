using Content.Shared._CE.Roles;
using Content.Shared.Actions;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._CE.Deduction;

[Serializable, NetSerializable]
public enum CEDeductionBoardUiKey : byte
{
    Key,
}

/// <summary>
/// Opens the deduction board built into a character - see the detective secret role.
/// </summary>
public sealed partial class CEOpenDeductionBoardActionEvent : InstantActionEvent;

/// <summary>
/// What the owner of a board noted about a resident and a role. Only <see cref="Yes"/> is scored.
/// </summary>
[Serializable, NetSerializable]
public enum CEDeductionMark : byte
{
    No,
    Maybe,
    Yes,
}

/// <summary>
/// One resident of the round on a deduction board.
/// </summary>
/// <param name="Marks">Notes of the board owner by role.</param>
/// <param name="Truth">Every role the resident held this round. Null until the round is over.</param>
[Serializable, NetSerializable]
public sealed record CEDeductionRow(
    NetEntity Resident,
    string Name,
    ProtoId<JobPrototype>? Job,
    Dictionary<ProtoId<CESecretRolePrototype>, CEDeductionMark> Marks,
    List<ProtoId<CESecretRolePrototype>>? Truth);

/// <summary>
/// Asks the server for the content of an opened board. The content is never put into a UI state,
/// since states are sent to everyone who can see the entity.
/// </summary>
[Serializable, NetSerializable]
public sealed class CEDeductionBoardRequestMessage : BoundUserInterfaceMessage;

/// <param name="score">Points the board has earned. Null until the round is over.</param>
[Serializable, NetSerializable]
public sealed class CEDeductionBoardDataMessage(List<CEDeductionRow> rows, int? score)
    : BoundUserInterfaceMessage
{
    public readonly List<CEDeductionRow> Rows = rows;
    public readonly int? Score = score;
}

/// <param name="mark">Null removes the mark.</param>
[Serializable, NetSerializable]
public sealed class CEDeductionBoardMarkMessage(NetEntity resident, ProtoId<CESecretRolePrototype> role, CEDeductionMark? mark)
    : BoundUserInterfaceMessage
{
    public readonly NetEntity Resident = resident;
    public readonly ProtoId<CESecretRolePrototype> Role = role;
    public readonly CEDeductionMark? Mark = mark;
}
