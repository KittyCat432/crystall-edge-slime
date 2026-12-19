using Content.Shared.Tools;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Packable;

/// <summary>
/// Structure that a tool, or an empty hand, turns back into an item.
/// </summary>
[RegisterComponent, NetworkedComponent, Access(typeof(CEPackableSystem))]
public sealed partial class CEPackableComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Result;

    [DataField]
    public int Count = 1;

    /// <summary>
    /// A tool with any of these qualities packs the structure. <c>CEHand</c> stands for an empty hand.
    /// </summary>
    [DataField]
    public List<ProtoId<ToolQualityPrototype>> Qualities = new() { "CEMatterManipulation" };

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Spawned where the structure stood.
    /// </summary>
    [DataField]
    public EntProtoId? Effect;

    [DataField]
    public SoundSpecifier? Sound;
}
