using System;
using System.Collections.Generic;
using System.Linq;
using SSMP.Game.Client.Entity.Component;
using SSMP.Networking.Packet;
using SSMP.Networking.Packet.Data;
using SSMP.Networking.Packet.Update;
using Xunit;

namespace SSMP.Game.Client.Entity.Component {
    /// <summary>EntityComponent.cs needs the game; EntityUpdate.cs names only this one.</summary>
    internal enum EntityComponentType : ushort { Thrown = 39 }
}

namespace SSMP.Tests {
    /// <summary>
    /// (0.7.4, NOTES 4208) One enemy's update on its way through the host's game: read from the datagram that came, kept
    /// for who comes in later, copied for each other player, built, and sent again when lost. Its bytes are the same
    /// however few objects that makes, and nobody's copy changes with another's.
    /// </summary>
    public class EntityUpdateBytesTests {
        private enum Id { Entity }

        private sealed class Update : UpdatePacket<Id> {
            protected override IPacketData InstantiatePacketDataFromId(Id packetId) =>
                new PacketDataCollection<ReliableEntityUpdate>();
        }

        private static byte[] Thrown(int seed) => Enumerable.Range(0, 24).Select(i => (byte) (seed + i)).ToArray();

        private static Update With(ushort sequence, ushort entity, params EntityNetworkData[] data) {
            var one = new ReliableEntityUpdate { Id = entity };
            one.UpdateTypes.Add(EntityUpdateType.Data);
            one.GenericData.AddRange(data);
            var all = new PacketDataCollection<ReliableEntityUpdate>();
            all.DataInstances.Add(one);
            var update = new Update { Sequence = sequence, Ack = 7 };
            update.SetSendingPacketData(Id.Entity, all);
            return update;
        }

        private static EntityNetworkData Data(byte[] bytes) {
            var data = new EntityNetworkData { Type = EntityComponentType.Thrown, SenderId = 1 };
            foreach (var b in bytes) data.Packet.Write(b);
            return data;
        }

        private static byte[] Built(Update update) {
            var raw = new Packet();
            update.CreatePacket(raw);
            return raw.ToArray();
        }

        /// <summary>That entity's data as the other side reads it, a view into the datagram as in the game.</summary>
        private static EntityNetworkData Read(byte[] datagram, ushort entity = 5) {
            var update = new Update();
            Assert.True(update.ReadPacket(new Packet(datagram, 2, datagram.Length - 2)));
            return ((PacketDataCollection<ReliableEntityUpdate>) update.GetPacketData()[Id.Entity]).DataInstances
                .Cast<ReliableEntityUpdate>().Single(e => e.Id == entity).GenericData.Single();
        }

        [Fact]
        public void An_update_and_its_resend_have_the_bytes_they_always_had() {
            var first = With(1, 5, Data(Thrown(10)));
            Assert.Equal("3600010007000000000000000000010100050010012700010018000A0B0C0D0E0F101112131415161718191A" +
                         "1B1C1D1E1F20210000000000",
                Convert.ToHexString(Built(first)));

            var next = With(2, 6, Data(Thrown(60)));
            next.SetLostReliableData(first);
            Assert.Equal("6000020007000000000000000000010100060010012700010018003C3D3E3F404142434445464748494A4B4C" +
                         "4D4E4F505152530001000100010100050010012700010018000A0B0C0D0E0F101112131415161718191A1B1C" +
                         "1D1E1F20210100010000",
                Convert.ToHexString(Built(next)));
        }

        [Fact]
        public void One_of_three_players_loses_it_and_gets_the_same_bytes_again() {
            var datagram = Built(With(1, 5, Data(Thrown(10))));
            var came = Read(datagram);
            var sent = Enumerable.Range(0, 3).Select(_ => With(1, 5, came.Clone())).ToArray();
            var kept = came.Clone();
            var arrived = sent.Select(Built).ToArray();

            Array.Fill(datagram, (byte) 0xEE);  // the datagram's bytes go to somebody else
            var second = Built(With(2, 5, Data(Thrown(90))));
            kept.Packet = Read(second).Packet.Copy();
            Array.Fill(second, (byte) 0xEE);
            ((PacketDataCollection<ReliableEntityUpdate>) sent[2].GetPacketData()[Id.Entity]).DataInstances
                .Cast<ReliableEntityUpdate>().Single().GenericData.Single().Packet.Clear();  // another player's, done with

            foreach (var bytes in arrived) Assert.Equal(Thrown(10), Read(bytes).Packet.ToArray());
            var again = With(2, 6, Data(Thrown(60)));
            again.SetLostReliableData(sent[1]);
            Assert.Equal(Thrown(10), Read(Built(again)).Packet.ToArray());
            Assert.Equal(Thrown(90), kept.Clone().Packet.ToArray());
        }

        /// <summary>The bytes made by that, in the calmest of five rounds (another test's collection counts as made).</summary>
        private static long Made(Action what) {
            what();
            return Enumerable.Range(0, 5).Min(_ => {
                var before = GC.GetAllocatedBytesForCurrentThread();
                what();
                return GC.GetAllocatedBytesForCurrentThread() - before;
            });
        }

        [Fact]
        public void The_bytes_are_copied_once_for_each_player_and_not_at_all_to_be_written_or_looked_at() {
            var came = Read(Built(With(1, 5, Data(new byte[8000]))));
            var own = Data(new byte[8000]);
            var room = new Packet(20000);
            Assert.InRange(Made(() => came.Clone()), 8000, 9000);
            Assert.InRange(Made(() => own.Clone()), 8000, 9000);
            Assert.InRange(Made(() => came.Packet.Copy()), 8000, 9000);
            Assert.InRange(Made(() => came.Packet.Peek()), 0, 200);
            Assert.InRange(Made(() => { room.Clear(); came.WriteData(room); }), 0, 200);
            Assert.InRange(Made(() => { room.Clear(); own.WriteData(room); }), 0, 200);
        }

        [Fact]
        public void A_look_reads_from_the_start_and_moves_no_other_reader() {
            var came = Read(Built(With(1, 5, Data(Thrown(10))))).Packet;
            Assert.Equal(10, came.ReadByte());
            Assert.Equal(10, came.Peek().ReadByte());
            Assert.Equal(11, came.ReadByte());
            var own = Data(Thrown(30)).Packet;
            Assert.Equal(30, own.Peek().ReadByte());
        }
    }
}
