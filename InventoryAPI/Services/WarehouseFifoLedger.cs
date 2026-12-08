using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace InventoryAPI.Services
{
    public sealed class WarehouseFifoException : Exception
    {
        public WarehouseFifoException(string message) : base(message) { }
    }

    // Pure ledger: only receipts, transfers and stock-out vouchers. No MaterialIssue dependency.
    public sealed class WarehouseFifoLedger
    {
        public sealed class Allocation
        {
            public string Source { get; set; } = "";
            public decimal Quantity { get; set; }
            public decimal Price { get; set; }
        }
        public sealed class Lot
        {
            public string Key { get; set; } = "";
            public int WarehouseId { get; set; }
            public DateTime Date { get; set; }
            public string? Unit { get; set; }
            public string? Color { get; set; }
            public decimal Price { get; set; }
            public decimal Remaining { get; set; }
            public decimal Reserved { get; set; }
            public decimal Available => Remaining - Reserved;
            public long Order { get; set; }
        }
        public List<Lot> Lots { get; } = new();
        public List<string> HistoricalIssues { get; } = new();
        // Legacy consumption can predate its recorded receipt. Carry the quantity
        // forward per warehouse; never make already-consumed stock available again.
        private readonly Dictionary<int, decimal> legacyDebt = new();
        public decimal OutstandingDebt(int warehouse) => legacyDebt.TryGetValue(warehouse, out var value) ? value : 0m;
        public bool HasOutstandingDebt => legacyDebt.Values.Any(x => x > 0m);
        private long order;
        private readonly Dictionary<string, decimal> reservations = new();

        // Reserve every saved allocation BEFORE replay. Backdated vouchers may
        // reference later receipts; legacy replay must not consume those units.
        public void ReserveRecorded(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return;
            foreach (var part in ReadAllocations(json))
                reservations[part.Source] = reservations.GetValueOrDefault(part.Source) + part.Quantity;
        }
        public static List<Allocation> ReadAllocations(string json)
        {
            List<Allocation>? parts;
            try { parts = JsonSerializer.Deserialize<List<Allocation>>(json); }
            catch (JsonException) { throw new WarehouseFifoException("تفاصيل تخصيص الدفعات غير صالحة."); }
            if (parts == null || parts.Count == 0 || parts.Any(x => string.IsNullOrWhiteSpace(x.Source) || x.Quantity <= 0)
                || parts.Select(x => x.Source).Distinct().Count() != parts.Count)
                throw new WarehouseFifoException("تفاصيل تخصيص الدفعات غير مكتملة.");
            return parts;
        }
        public List<Lot> AvailableNow(int warehouse, string? unit = null, string? color = null, bool matchUnit = false)
            => Eligible(warehouse, DateTime.MaxValue, unit, color, matchUnit);


        public static string NormalizeUnit(string? value)
        {
            var v = (value ?? "").Trim().ToLowerInvariant();
            return v switch
            {
                "م" or "متر" or "meter" or "metre" or "m" => "m",
                "حبة" or "حبه" or "قطعة" or "قطعه" or "pcs" or "piece" or "pc" => "pc",
                "لوح" or "board" or "sheet" => "sheet",
                "كيلو" or "كجم" or "كغ" or "kg" or "كيلوجرام" => "kg",
                _ => v
            };
        }
        public void Receive(string key, int warehouse, DateTime date, decimal qty,
            decimal price, string? unit, string? color)
        {
            if (qty < 0 || Lots.Any(x => x.Key == key))
                throw new WarehouseFifoException($"بيانات دفعة غير صالحة: {key}");
            var reserved = reservations.GetValueOrDefault(key);
            if (reserved > qty) throw new WarehouseFifoException($"كمية الدفعة {key} أقل من تخصيصاتها المحفوظة؛ لم تتغير الأسعار.");
            var settled = Math.Min(qty - reserved, OutstandingDebt(warehouse));
            legacyDebt[warehouse] = OutstandingDebt(warehouse) - settled;
            Lots.Add(new Lot { Key = key, WarehouseId = warehouse, Date = date,
                Remaining = qty - settled, Reserved = reserved, Price = price, Unit = unit, Color = color, Order = order++ });
        }
        public decimal Balance(int warehouse) => Lots.Where(x => x.WarehouseId == warehouse).Sum(x => x.Remaining) - OutstandingDebt(warehouse);
        public List<Lot> Eligible(int warehouse, DateTime date, string? unit = null,
            string? color = null, bool matchUnit = false)
        {
            return Lots.Where(x => x.WarehouseId == warehouse && x.Available > 0 &&
                    x.Date.Date <= date.Date && (!matchUnit || NormalizeUnit(x.Unit) == NormalizeUnit(unit)) &&
                    (!matchUnit || string.IsNullOrWhiteSpace(color) || string.IsNullOrWhiteSpace(x.Color) ||
                     string.Equals(x.Color.Trim(), color.Trim(), StringComparison.OrdinalIgnoreCase)))
                .OrderBy(x => x.Date).ThenBy(x => x.Order).ToList();
        }
        public List<Allocation> Take(List<Lot> lots, decimal quantity, bool positivePrice)
        {
            if (quantity <= 0 || lots.Sum(x => x.Available) < quantity)
                throw new WarehouseFifoException("كميات الدفعات المتاحة لا تكفي للحركة؛ راجع سندات الإضافة والحركات السابقة.");
            // Plan completely before mutating; do not skip an unpriced oldest lot.
            decimal left = quantity;
            var result = new List<Allocation>();
            foreach (var lot in lots)
            {
                if (left <= 0) break;
                var take = Math.Min(left, lot.Available);
                if (positivePrice && lot.Price <= 0)
                    throw new WarehouseFifoException($"الدفعة الأقدم {lot.Key} بدون تكلفة موجبة؛ يلزم تصحيح مصدر تكلفتها.");
                result.Add(new Allocation { Source = lot.Key, Quantity = take, Price = lot.Price });
                left -= take;
            }
            foreach (var part in result) Lots.Single(x => x.Key == part.Source).Remaining -= part.Quantity;
            return result;
        }
        public List<Allocation> ConsumeRecorded(string json, int warehouse, decimal quantity, string reference)
        {
            List<Allocation>? parts;
            try { parts = JsonSerializer.Deserialize<List<Allocation>>(json); }
            catch (JsonException) { throw new WarehouseFifoException($"تخصيص دفعات غير صالح: {reference}"); }
            if (parts == null || parts.Count == 0 || parts.Any(x => x.Quantity <= 0) ||
                parts.Sum(x => x.Quantity) != quantity || parts.Select(x => x.Source).Distinct().Count() != parts.Count)
                throw new WarehouseFifoException($"تخصيص دفعات غير مكتمل: {reference}");
            foreach (var part in parts)
            {
                var source = Lots.SingleOrDefault(x => x.Key == part.Source);
                if (source == null || source.WarehouseId != warehouse || source.Remaining < part.Quantity || source.Price != part.Price)
                    throw new WarehouseFifoException($"الحركة {reference} تعتمد على الدفعة {part.Source}؛ التعديل يحذف أو يغير كمية/تكلفة مستخدمة. لم يتم الحفظ.");
            }
            foreach (var part in parts)
            {
                var source = Lots.Single(x => x.Key == part.Source);
                source.Remaining -= part.Quantity;
                source.Reserved = Math.Max(0m, source.Reserved - part.Quantity);
            }
            return parts;
        }
        public void ConsumeLegacy(int warehouse, DateTime date, decimal quantity, string reference)
        {
            var lots = Eligible(warehouse, date);
            var available = lots.Sum(x => x.Available);
            if (available < quantity)
            {
                HistoricalIssues.Add($"{reference}: مستودع {warehouse}، كمية بلا دفعات سابقة {quantity - available}.");
                legacyDebt[warehouse] = OutstandingDebt(warehouse) + quantity - available;
            }
            if (Math.Min(quantity, available) > 0) Take(lots, Math.Min(quantity, available), false);
        }
        public void ReplayTransfer(int itemId, int from, int to, DateTime date, decimal quantity,
            decimal savedPrice, string? unit, string? color, string? allocations)
        {
            if (string.IsNullOrWhiteSpace(allocations))
            {
                ConsumeLegacy(from, date, quantity, $"بند تحويل {itemId}");
                // Historical prices are snapshots, not retrospectively revalued by this fix.
                Receive($"T:{itemId}:0", to, date, quantity, savedPrice, unit, color);
            }
            else
            {
                var parts = ConsumeRecorded(allocations, from, quantity, $"بند تحويل {itemId}");
                for (int n = 0; n < parts.Count; n++)
                    Receive($"T:{itemId}:{n}", to, date, parts[n].Quantity, parts[n].Price, unit, color);
            }
        }
        public static decimal Cost(IEnumerable<Allocation> parts) =>
            Math.Round(parts.Sum(x => x.Quantity * x.Price), 2, MidpointRounding.AwayFromZero);
        public static string Serialize(List<Allocation> parts) => JsonSerializer.Serialize(parts);
    }
}
