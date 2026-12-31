using SSMP.Networking.Packet;
using SSMP.Networking.Packet.Data;

namespace BossRule;

/// <summary>
/// BossRule's packets between the players' games and the server.
/// </summary>
internal enum BossPacketId {
    WaitStatus,
    FightStarted,
    Downed,
    BossDefeated,
    Outcome,
    ArenaFollow,
    Mark,
    CutsceneState,
    BossReady,
    Dialogue,
    DropTaken,
    TollCoins,
    Greeting,
    Fight,
    Echo,
    RewardAsk,
    RewardGrant,
    RewardGiven,
    RepairHearts,
    HeartsOn,
    Revive,
    GaveUp,
    Rooms,
    DeadForGood,
    Ghosts,
    Music
}

internal abstract class BossPacket : IPacketData {
    public bool IsReliable => true;

    public virtual bool DropReliableDataIfNewerExists => false;

    public abstract void WriteData(IPacket packet);

    public abstract void ReadData(IPacket packet);

    public static IPacketData Create(BossPacketId id) => id switch {
        BossPacketId.WaitStatus => new WaitStatus(),
        BossPacketId.FightStarted => new FightStarted(),
        BossPacketId.Downed => new Downed(),
        BossPacketId.BossDefeated => new BossDefeated(),
        // (0.3.21) a collection: two words in one update (a faller's two platforms' resets) both arrive; as single data
        // the second replaced the first (crumble_reset, 2026-11-10_183308)
        BossPacketId.ArenaFollow => new PacketDataCollection<ArenaFollow>(),
        BossPacketId.Mark => new Mark(),
        BossPacketId.CutsceneState => new PacketDataCollection<CutsceneState>(),
        BossPacketId.BossReady => new BossReady(),
        BossPacketId.Dialogue => new PacketDataCollection<DialogueMessage>(),
        // (0.7.4) a collection: two morsels taken in one update both arrive; as single data the second replaced the first
        BossPacketId.DropTaken => new PacketDataCollection<DropTaken>(),
        BossPacketId.TollCoins => new TollCoins(),
        // (0.3.22) a collection: her greeting enters several states in one frame (Do Camlock?, Shout Burst, Hero Anim)
        BossPacketId.Greeting => new PacketDataCollection<GreetingState>(),
        BossPacketId.Fight => new PacketDataCollection<FightFrame>(),
        BossPacketId.Echo => new PacketDataCollection<EchoState>(),
        BossPacketId.RewardAsk or BossPacketId.RewardGrant or BossPacketId.RewardGiven or BossPacketId.RepairHearts
            or BossPacketId.HeartsOn => new RewardRun(),
        BossPacketId.Revive or BossPacketId.GaveUp or BossPacketId.DeadForGood => new Revive(),
        BossPacketId.Ghosts => new GhostWord(),
        BossPacketId.Music => new MusicWord(),
        BossPacketId.Rooms => new PacketDataCollection<Revive>(),  // a player and the room they are in
        // (0.7.2) a collection: two players' downs, or a down and a revive, in one update both arrive
        _ => new PacketDataCollection<Outcome>()
    };

    protected static void WriteIds(IPacket packet, ushort[] ids) {
        packet.Write((byte) ids.Length);
        foreach (var id in ids) packet.Write(id);
    }

    protected static ushort[] ReadIds(IPacket packet) {
        var ids = new ushort[packet.ReadByte()];
        for (var i = 0; i < ids.Length; i++) ids[i] = packet.ReadUShort();
        return ids;
    }
}

/// <summary>
/// The scene host's waiting line for a boss room (empty once nobody is missing), shown to the players in that room.
/// </summary>
internal class WaitStatus : BossPacket {
    public string Scene = "";
    public string Message = "";

    // Only the newest line matters
    public override bool DropReliableDataIfNewerExists => true;

    public override void WriteData(IPacket packet) {
        packet.Write(Scene);
        packet.Write(Message);
    }

    public override void ReadData(IPacket packet) {
        Scene = packet.ReadString();
        Message = packet.ReadString();
    }
}

/// <summary>
/// A listed boss fight started in a room, with the players in its arena at that moment. From the scene host:
/// the other players in the arena, and whether the sender is in it. From the server, to each player in the room: all
/// fighters, the receiver's own id (SSMP's client API does not tell a player their id), and (0.7.3) FightOutcome.Word.
/// </summary>
internal class FightStarted : BossPacket {
    public string Scene = "";
    public string Flag = "";
    public ushort[] Fighters = [];
    public bool SenderFights;
    public ushort Self;
    public ushort Word;

    public override void WriteData(IPacket packet) {
        packet.Write(Scene);
        packet.Write(Flag);
        WriteIds(packet, Fighters);
        packet.Write(SenderFights);
        packet.Write(Self);
        packet.Write(Word);
    }

    public override void ReadData(IPacket packet) {
        Scene = packet.ReadString();
        Flag = packet.ReadString();
        Fighters = ReadIds(packet);
        SenderFights = packet.ReadBool();
        Self = packet.ReadUShort();
        Word = packet.ReadUShort();
    }
}

/// <summary>
/// (coop) A player's game has a listed boss room's boss: its start gate is armed and every body is there. From a game:
/// the room; from the server, to the other players in the room: with the sender's id. The game that runs the boss holds
/// the fight's start for it (StartGate, ReadyWait).
/// </summary>
internal class BossReady : BossPacket {
    public string Scene = "";
    public ushort Player;

    public override void WriteData(IPacket packet) {
        packet.Write(Scene);
        packet.Write(Player);
    }

    public override void ReadData(IPacket packet) {
        Scene = packet.ReadString();
        Player = packet.ReadUShort();
    }
}

/// <summary>
/// The sending player went down in a room. Waits (0.7.2): its game holds the death while a friend may come; false: it saw
/// nobody standing with it and dies now.
/// </summary>
internal class Downed : BossPacket {
    public string Scene = "";
    public bool Waits;
    public bool ForGood;  // (0.7.4) a death there is one for good (Spectate.SteelDeath)

    public override void WriteData(IPacket packet) {
        packet.Write(Scene);
        packet.Write(Waits);
        packet.Write(ForGood);
    }

    public override void ReadData(IPacket packet) {
        Scene = packet.ReadString();
        Waits = packet.ReadBool();
        ForGood = packet.ReadBool();
    }
}

/// <summary>
/// (0.7.2) As Revive: the sending player held Up long enough beside the downed Player of this room. As GaveUp: the sending
/// player's own wait is over (Player is not read).
/// </summary>
internal class Revive : BossPacket {
    public string Scene = "";
    public ushort Player;

    public override void WriteData(IPacket packet) {
        packet.Write(Scene);
        packet.Write(Player);
    }

    public override void ReadData(IPacket packet) {
        Scene = packet.ReadString();
        Player = packet.ReadUShort();
    }
}

/// <summary>
/// (0.7.4, Steel Soul with friends) The server's word to each player: who is dead for good, and whether the run is over. A
/// game asks for it with an empty one. Each word holds everything, so a later one may replace an earlier.
/// </summary>
internal class GhostWord : BossPacket {
    public bool Steel;
    public bool Here;                    // the player it is sent to is dead for good
    public bool Over;
    public bool PlayedAlone;             // nobody else has ever played in the save
    public ushort[] Others = [];         // the other players in the game who are
    public string[] Living = [];         // by name, in the game or not

    public override void WriteData(IPacket packet) {
        packet.Write(Steel);
        packet.Write(Here);
        packet.Write(Over);
        packet.Write(PlayedAlone);
        WriteIds(packet, Others);
        packet.Write((byte) Living.Length);
        foreach (var name in Living) packet.Write(name);
    }

    public override void ReadData(IPacket packet) {
        Steel = packet.ReadBool();
        Here = packet.ReadBool();
        Over = packet.ReadBool();
        PlayedAlone = packet.ReadBool();
        Others = ReadIds(packet);
        Living = new string[packet.ReadByte()];
        for (var i = 0; i < Living.Length; i++) Living[i] = packet.ReadString();
    }
}

/// <summary>
/// (0.7.4, Steel Soul with friends) What a story scene did to a living player's game that a ghost's, which plays none, must
/// be told: the music it plays now, by its cue's name ("" for none), whether the dark round the hero was opened, and whether
/// the masks show. Told while anyone is dead for good. The server passes it to every other player with the sender's id.
/// </summary>
internal class MusicWord : BossPacket {
    public string Cue = "";
    public bool Wide, Masks;
    public ushort Word;     // counts the sender's words: one sent again can come after a newer one
    public ushort Player;

    public override void WriteData(IPacket packet) {
        packet.Write(Cue);
        packet.Write(Wide);
        packet.Write(Masks);
        packet.Write(Word);
        packet.Write(Player);
    }

    public override void ReadData(IPacket packet) {
        Cue = packet.ReadString();
        Wide = packet.ReadBool();
        Masks = packet.ReadBool();
        Word = packet.ReadUShort();
        Player = packet.ReadUShort();
    }
}

/// <summary>
/// The boss of a room was beaten (sent by that room's scene host).
/// </summary>
internal class BossDefeated : BossPacket {
    public string Scene = "";

    public override void WriteData(IPacket packet) => packet.Write(Scene);

    public override void ReadData(IPacket packet) => Scene = packet.ReadString();
}

/// <summary>
/// What happens to players of a boss fight: watch, come back (won) or die normally (wiped); Kind is an OutcomeKind.
/// (0.7.2) To players down outside one too. Self: the receiver's own id. (0.7.3) Whether a room's fight is on; Word:
/// FightOutcome.Word.
/// </summary>
internal class Outcome : BossPacket {
    public string Scene = "";
    public byte Kind;
    public ushort[] Players = [];
    public ushort Self;
    public ushort Word;

    public override void WriteData(IPacket packet) {
        packet.Write(Scene);
        packet.Write(Kind);
        WriteIds(packet, Players);
        packet.Write(Self);
        packet.Write(Word);
    }

    public override void ReadData(IPacket packet) {
        Scene = packet.ReadString();
        Kind = packet.ReadByte();
        Players = ReadIds(packet);
        Self = packet.ReadUShort();
        Word = packet.ReadUShort();
    }
}

/// <summary>
/// The scene host's arena reached the catalog's follow state of a fight (its intro runs there only); the server passes
/// it to the other players in the room.
/// </summary>
internal class ArenaFollow : BossPacket {
    public string Scene = "";
    public string Flag = "";
    public string State = "";

    public override void WriteData(IPacket packet) {
        packet.Write(Scene);
        packet.Write(Flag);
        packet.Write(State);
    }

    public override void ReadData(IPacket packet) {
        Scene = packet.ReadString();
        Flag = packet.ReadString();
        State = packet.ReadString();
    }
}

/// <summary>
/// A room's cutscene (by its catalog name) entered a state in its leader's game, the seq-th that run told: from that game
/// to the server, and from the server to the room's other players. Sent as collection data: as single data a second state
/// in the same send overwrote the first (a shrine's End and Set Finished come in one frame).
/// </summary>
internal class CutsceneState : BossPacket {
    public string Scene = "";
    public string Name = "";
    public string State = "";
    public ushort Seq;

    /// <summary>(0.7 sounds B, NOTES 2147) The sender's id, stamped by the server (a run's leader: its first, seq 1, opens the run for HeartGrants).</summary>
    public ushort From;

    /// <summary>(0.7.3) A trip's place (Trip): the scene its rider picked; empty for every other cutscene.</summary>
    public string To = "";

    public override void WriteData(IPacket packet) {
        packet.Write(Scene);
        packet.Write(Name);
        packet.Write(State);
        packet.Write(Seq);
        packet.Write(From);
        packet.Write(To);
    }

    public override void ReadData(IPacket packet) {
        Scene = packet.ReadString();
        Name = packet.ReadString();
        State = packet.ReadString();
        Seq = packet.ReadUShort();
        From = packet.ReadUShort();
        To = packet.ReadString();
    }
}

/// <summary>(0.7 sounds B, NOTES 2154) A Silk Heart run's reward (HeartGrants): a game's ask at its own add and its
/// "given" after it (to the server), the grant (to the asker). Leader is HeartGrants.Me when the asker leads.
/// (0.7.1 World) HeartsOn, from the server to every game: Name is the rooms whose heart is being taken.</summary>
internal class RewardRun : BossPacket {
    public string Name = "";
    public ushort Leader;

    public override void WriteData(IPacket packet) {
        packet.Write(Name);
        packet.Write(Leader);
    }

    public override void ReadData(IPacket packet) {
        Name = packet.ReadString();
        Leader = packet.ReadUShort();
    }
}

/// <summary>
/// A player marked a moment (the mark key): from the presser's game to the server, and from the server to every other
/// connected player, whose game writes its own record under the same id.
/// </summary>
internal class Mark : BossPacket {
    public string Id = "";
    public string By = "";

    public override void WriteData(IPacket packet) {
        packet.Write(Id);
        packet.Write(By);
    }

    public override void ReadData(IPacket packet) {
        Id = packet.ReadString();
        By = packet.ReadString();
    }
}

/// <summary>
/// (coop) A page of a friend's talk, or a quest they took or finished (DialogueShare's encoding): from the talker's game to
/// the server, and from the server to every other connected player. Sent as collection data: as single data a second page
/// in the same send overwrote the first.
/// </summary>
internal class DialogueMessage : BossPacket {
    public string Body = "";

    public override void WriteData(IPacket packet) => packet.Write(Body);

    public override void ReadData(IPacket packet) => Body = packet.ReadString();
}

/// <summary>
/// (0.3.21) A take of an enemy's item drop (<see cref="DropShare"/>): from the taker's game to the server; from the server
/// to every other connected player when it is the drop's first take, or back to the taker (Lost) when another game's
/// came first.
/// </summary>
internal class DropTaken : BossPacket {
    public string Scene = "";
    public string Id = "";
    public bool Lost;

    public override void WriteData(IPacket packet) {
        packet.Write(Scene);
        packet.Write(Id);
        packet.Write(Lost);
    }

    public override void ReadData(IPacket packet) {
        Scene = packet.ReadString();
        Id = packet.ReadString();
        Lost = packet.ReadBool();
    }
}

/// <summary>
/// (0.3.21) A toll machine's payment sound (<see cref="TollFollow"/>): the payer's scene and the state of its machine's
/// payment sub-FSM that played it, from the payer's game to the server and on to every other connected player.
/// </summary>
internal class TollCoins : BossPacket {
    public string Scene = "";
    public string State = "";

    public override void WriteData(IPacket packet) {
        packet.Write(Scene);
        packet.Write(State);
    }

    public override void ReadData(IPacket packet) {
        Scene = packet.ReadString();
        State = packet.ReadString();
    }
}

/// <summary>(0.3.22) A state Shakra's greeting entered in the walker's game (Fsm, State), or a line she spoke there
/// (Fsm "voice", State her voice table) (GreetingFollow).</summary>
internal class GreetingState : BossPacket {
    public string Scene = "";
    public string Fsm = "";
    public string State = "";

    public override void WriteData(IPacket packet) {
        packet.Write(Scene);
        packet.Write(Fsm);
        packet.Write(State);
    }

    public override void ReadData(IPacket packet) {
        Scene = packet.ReadString();
        Fsm = packet.ReadString();
        State = packet.ReadString();
    }
}

/// <summary>(0.7 sounds B) An echoed state a room FSM entered in the sender's game: its scene, its object's path, the
/// FSM, the state, and the object's x scale and place there (its facing; a Lead echo's sound plays at X, Y), and how many
/// of the state's actions ran there (a Lead echo plays only those); the player who sent it, set by the server (a Scene
/// echo stops when they leave) (StateEcho).</summary>
internal class EchoState : BossPacket {
    public string Scene = "";
    public string Path = "";
    public string Fsm = "";
    public string State = "";
    public float ScaleX;
    public float X;
    public float Y;
    public byte Ran;
    public ushort Player;

    public override void WriteData(IPacket packet) {
        packet.Write(Scene);
        packet.Write(Path);
        packet.Write(Fsm);
        packet.Write(State);
        packet.Write(ScaleX);
        packet.Write(X);
        packet.Write(Y);
        packet.Write(Ran);
        packet.Write(Player);
    }

    public override void ReadData(IPacket packet) {
        Scene = packet.ReadString();
        Path = packet.ReadString();
        Fsm = packet.ReadString();
        State = packet.ReadString();
        ScaleX = packet.ReadFloat();
        X = packet.ReadFloat();
        Y = packet.ReadFloat();
        Ran = packet.ReadByte();
        Player = packet.ReadUShort();
    }
}

/// <summary>(0.3.22) A frame of Shakra's fight in the scene host's game: the state it entered (empty for a look
/// alone), her place, turn, facing, whether she shows, and her clip (FightFollow).</summary>
internal class FightFrame : BossPacket {
    public string Scene = "";
    public string State = "";
    public float X;
    public float Y;
    public float Angle;
    public bool Right;
    public bool Shown;
    public string Clip = "";

    public override void WriteData(IPacket packet) {
        packet.Write(Scene);
        packet.Write(State);
        packet.Write(X);
        packet.Write(Y);
        packet.Write(Angle);
        packet.Write(Right);
        packet.Write(Shown);
        packet.Write(Clip);
    }

    public override void ReadData(IPacket packet) {
        Scene = packet.ReadString();
        State = packet.ReadString();
        X = packet.ReadFloat();
        Y = packet.ReadFloat();
        Angle = packet.ReadFloat();
        Right = packet.ReadBool();
        Shown = packet.ReadBool();
        Clip = packet.ReadString();
    }
}
