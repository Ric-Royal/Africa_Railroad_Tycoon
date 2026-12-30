// Engineering check only. Synthetic shipments, fixed destinations, no game assets.
// .NET 10 SDK: dotnet run --file tools/CampaignAudit.cs
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

public static class CampaignAudit
{
    const int Locations = 2048;
    const int DaysInQueue = 8;
    static readonly DateOnly Opening = new DateOnly(2020, 1, 1);
    static readonly DateOnly Halfway = new DateOnly(2120, 1, 1);
    static readonly DateOnly End = new DateOnly(2220, 1, 1);
    static readonly int[] TripDays = { 2, 1, 7, 3, 1 };

    private sealed class Ledger
    {
        public int Day;
        public long Produced, Consumed, Sent, Arrived, Count;
        public readonly long[] Stock = new long[Locations];
        public readonly long[] Pending = new long[DaysInQueue * Locations];

        public void Tick()
        {
            int slot = Day % DaysInQueue * Locations;
            for (int i = 0; i < Locations; i++)
            {
                long amount = Pending[slot+i];
                Stock[i] += amount;
                Arrived += amount;
                Pending[slot+i] = 0;
            }
            for (int i = 0; i < Locations; i++)
            {
                int mode = (Day + i) % TripDays.Length;
                long output = 7000L + (i * 37 + Day * 19) % 6001;
                long need = 7000L + (i * 23 + Day * 41) % 6001;
                long available = Stock[i] + output;
                long local = Math.Min(available, need);
                long cargo = Math.Min(available - local, 500L + mode * 550);
                Stock[i] = available - local - cargo;
                Produced += output;
                Consumed += local;
                if (cargo == 0) continue;
                int dest = (i + 1 + mode * 47) % Locations;
                int due = (Day + TripDays[mode]) % DaysInQueue;
                Pending[due * Locations + dest] += cargo;
                Sent += cargo;
                Count++;
            }
            Day++;
        }

        public void Reconcile()
        {
            long stock = 0, inTransit = 0;
            foreach (long v in Stock) { if (v < 0) throw new InvalidDataException(); stock += v; }
            foreach (long v in Pending) { if (v < 0) throw new InvalidDataException(); inTransit += v; }
            if (Produced != stock + Consumed + inTransit || Sent != Arrived + inTransit)
                throw new InvalidDataException("Freight imbalance on day " + Day);
        }

        public byte[] Save()
        {
            using var bytes = new MemoryStream();
            using var writer = new BinaryWriter(bytes);
            writer.Write(Day);
            foreach (long n in new[] { Produced, Consumed, Sent, Arrived, Count }) writer.Write(n);
            foreach (long n in Stock) writer.Write(n);
            foreach (long n in Pending) writer.Write(n);
            writer.Flush();
            return bytes.ToArray();
        }

        public static Ledger Load(byte[] data)
        {
            using var reader = new BinaryReader(new MemoryStream(data));
            var state = new Ledger {
                Day = reader.ReadInt32(), Produced = reader.ReadInt64(), Consumed = reader.ReadInt64(),
                Sent = reader.ReadInt64(), Arrived = reader.ReadInt64(), Count = reader.ReadInt64()
            };
            for (int i = 0; i < state.Stock.Length; i++) state.Stock[i] = reader.ReadInt64();
            for (int i = 0; i < state.Pending.Length; i++) state.Pending[i] = reader.ReadInt64();
            state.Reconcile();
            return state;
        }
    }

    private static byte[] Run(bool reload)
    {
        var state = new Ledger();
        var timer = Stopwatch.StartNew();
        int checks = 0;
        for (var date = Opening; date < End; date = date.AddDays(1))
        {
            if (date == Halfway && reload) state = Ledger.Load(state.Save());
            state.Tick();
            if (date.AddDays(1).Day == 1) { state.Reconcile(); checks++; }
        }
        timer.Stop();
        long seconds = state.Day * 86400L;
        if (state.Day != 73048 || checks != 2400 || seconds != 6311347200L)
            throw new InvalidDataException("Calendar mismatch");
        Console.WriteLine($"reload={reload} days={state.Day} months={checks} visits={state.Day * (long)Locations} shipments={state.Count} seconds={timer.Elapsed.TotalSeconds:F3}");
        return state.Save();
    }

    public static void Main()
    {
        Console.WriteLine(RuntimeInformation.FrameworkDescription + " " + RuntimeInformation.ProcessArchitecture);
        var first = Run(false);
        var second = Run(true);
        if (!first.AsSpan().SequenceEqual(second)) throw new InvalidDataException("Reload mismatch");
        Console.WriteLine("PASS  " + Convert.ToHexString(SHA256.HashData(first)));
    }
}
