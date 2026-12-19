using Content.Shared.Administration.Logs;
using Content.Shared.Construction;
using Content.Shared.Construction.EntitySystems;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Database;
using Content.Shared.Destructible;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Lock;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.Storage;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.Tools;
using Content.Shared.Tools.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._CE.Packable;

/// <summary>
/// Packs <see cref="CEPackableComponent"/> structures back into items. Nothing of the structure's state survives,
/// whatever it stored is dropped.
/// </summary>
public sealed partial class CEPackableSystem : EntitySystem
{
    private static readonly ProtoId<ToolQualityPrototype> HandQuality = "CEHand";

    [Dependency] private INetManager _net = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private LockSystem _lock = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStackSystem _stack = default!;
    [Dependency] private SharedToolSystem _tool = default!;

    // Goes first, so the tool packs the structure instead of being put inside it or unanchoring it.
    [SubscribeLocalEvent(before: [typeof(SharedStorageSystem), typeof(ItemSlotsSystem), typeof(AnchorableSystem)])]
    private void OnInteractUsing(Entity<CEPackableComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        foreach (var quality in ent.Comp.Qualities)
        {
            if (!_tool.HasQuality(args.Used, quality))
                continue;

            if (_lock.IsLocked(ent.Owner))
            {
                args.Handled = true;
                _popup.PopupClient(Loc.GetString("entity-storage-component-locked-message"), ent, args.User);
                return;
            }

            args.Handled = _tool.UseTool(args.Used,
                args.User,
                ent,
                (float) ent.Comp.Delay.TotalSeconds,
                quality,
                new CEPackDoAfterEvent());
            return;
        }
    }

    [SubscribeLocalEvent]
    private void OnInteractHand(Entity<CEPackableComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled || !ent.Comp.Qualities.Contains(HandQuality))
            return;

        if (_lock.IsLocked(ent.Owner))
        {
            args.Handled = true;
            _popup.PopupClient(Loc.GetString("entity-storage-component-locked-message"), ent, args.User);
            return;
        }

        var doAfterArgs = new DoAfterArgs(EntityManager, args.User, ent.Comp.Delay, new CEPackDoAfterEvent(), ent, target: ent)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
        };

        args.Handled = _doAfter.TryStartDoAfter(doAfterArgs);
    }

    [SubscribeLocalEvent]
    private void OnPackDoAfter(Entity<CEPackableComponent> ent, ref CEPackDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || _lock.IsLocked(ent.Owner))
            return;

        args.Handled = true;

        // Spawned and deleted on the server only: predicting it would flicker.
        if (_net.IsClient || TerminatingOrDeleted(ent))
            return;

        DropContents(ent);

        for (var i = 0; i < ent.Comp.Count; i++)
        {
            var result = SpawnNextToOrDrop(ent.Comp.Result, ent);

            // A stackable result comes as one stack of the whole count.
            if (TryComp<StackComponent>(result, out var stack))
            {
                _stack.SetCount((result, stack), ent.Comp.Count);
                break;
            }
        }

        var coords = Transform(ent).Coordinates;
        if (ent.Comp.Effect is { } effect)
            Spawn(effect, coords);

        _audio.PlayPvs(ent.Comp.Sound, coords);

        _adminLog.Add(LogType.Construction, LogImpact.Low,
            $"{ToPrettyString(args.User):player} packed {ToPrettyString(ent):entity}");
        QueueDel(ent);
    }

    [SubscribeLocalEvent]
    private void OnExamined(Entity<CEPackableComponent> ent, ref ExaminedEvent args)
    {
        var tools = new List<string>();
        foreach (var quality in ent.Comp.Qualities)
        {
            if (_proto.TryIndex(quality, out var tool))
                tools.Add(Loc.GetString(tool.ToolName));
        }

        args.PushMarkup(Loc.GetString("ce-packable-examine", ("tools", string.Join(", ", tools))));
    }

    [SubscribeLocalEvent]
    private void OnDestruction(Entity<CEPackableComponent> ent, ref DestructionEventArgs args)
    {
        DropContents(ent);
    }

    private void DropContents(EntityUid uid)
    {
        if (TryComp<StorageComponent>(uid, out var storage))
            _container.EmptyContainer(storage.Container);

        // Upstream systems drop their contents on this: material storage, item slots, straps.
        RaiseLocalEvent(uid, new MachineDeconstructedEvent());
    }
}

[Serializable, NetSerializable]
public sealed partial class CEPackDoAfterEvent : SimpleDoAfterEvent;
