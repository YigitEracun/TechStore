using Microsoft.ML;
using Microsoft.ML.Data;
using Microsoft.ML.Transforms.TimeSeries;
using TechStore.Models;
using TechStore.ViewModels;

namespace TechStore.Services
{
    public class MlAnalyticsService
    {
        private readonly MLContext _ml;

        public MlAnalyticsService()
        {
            _ml = new MLContext(seed: 42);
        }

        // ══════════════════════════════════════════════════════════════
        // 1. SATIŞ TAHMİNİ — SSA
        // ══════════════════════════════════════════════════════════════

        public List<ForecastPoint> ForecastSales(
            List<Order> completedOrders,
            DateTime now,
            int horizonDays = 14,
            int historyDays = 90)
        {
            var result = new List<ForecastPoint>();

            var dailySales = Enumerable.Range(0, historyDays)
                .Select(i =>
                {
                    var date = now.Date.AddDays(-(historyDays - 1 - i));
                    var rev  = completedOrders
                        .Where(o => o.CreatedAt.Date == date)
                        .Sum(o => o.TotalPrice);
                    return (date, rev);
                }).ToList();

            foreach (var (date, rev) in dailySales)
                result.Add(new ForecastPoint
                {
                    Date       = date.ToString("dd MMM"),
                    Actual     = rev,
                    IsForecast = false
                });

            if (dailySales.Count < 4)
            {
                AppendFlatForecast(result, now, horizonDays,
                    dailySales.Any() ? dailySales.Average(d => (double)d.rev) : 0);
                return result;
            }

            try
            {
                var tsData   = dailySales.Select(d => new TsPoint { Value = (float)d.rev }).ToList();
                var dataView = _ml.Data.LoadFromEnumerable(tsData);
                int windowSize = Math.Max(2, Math.Min(7, dailySales.Count / 4));

                var pipeline = _ml.Forecasting.ForecastBySsa(
                    outputColumnName:           "Forecast",
                    inputColumnName:            "Value",
                    windowSize:                 windowSize,
                    seriesLength:               dailySales.Count,
                    trainSize:                  dailySales.Count,
                    horizon:                    horizonDays,
                    confidenceLevel:            0.95f,
                    confidenceLowerBoundColumn: "LowerBound",
                    confidenceUpperBoundColumn: "UpperBound");

                var fittedModel = pipeline.Fit(dataView);
                var engine      = fittedModel.CreateTimeSeriesEngine<TsPoint, TsForecastOutput>(_ml);
                var output      = engine.Predict();

                for (int i = 0; i < horizonDays; i++)
                    result.Add(new ForecastPoint
                    {
                        Date       = now.Date.AddDays(i + 1).ToString("dd MMM"),
                        Forecast   = Clamp(output.Forecast[i]),
                        UpperBound = Clamp(output.UpperBound[i]),
                        LowerBound = Clamp(output.LowerBound[i]),
                        IsForecast = true
                    });
            }
            catch
            {
                var avg = (double)dailySales.TakeLast(7).Average(d => d.rev);
                AppendFlatForecast(result, now, horizonDays, avg);
            }

            return result;
        }

        // ══════════════════════════════════════════════════════════════
        // 2. STOK TAVSİYELERİ — SSA velocity + kural motoru
        // ══════════════════════════════════════════════════════════════

        public List<StockRecommendation> BuildRecommendations(
            List<Product> products,
            List<StockMovement> movements)
        {
            var recs   = new List<StockRecommendation>();
            var cutoff = DateTime.Now.AddDays(-60);
            var outMov = movements.Where(m => m.Type == "OUT" && m.CreatedAt >= cutoff).ToList();

            foreach (var p in products)
            {
                var moves = outMov
                    .Where(m => m.ProductId == p.ProductId)
                    .OrderBy(m => m.CreatedAt).ToList();

                var (velocity, method) = EstimateVelocity(moves, DateTime.Now);
                int daysLeft = velocity > 0 ? (int)(p.StockQuantity / velocity) : 999;

                string? type   = null;
                string  action = "";
                int     sugQty = 0;

                if (p.StockQuantity == 0)
                {
                    type   = "CRITICAL";
                    action = "Restock immediately — product is out of stock.";
                    sugQty = (int)Math.Max(velocity * 30, p.MinStockLevel * 3);
                }
                else if (daysLeft <= 7 && velocity > 0)
                {
                    type   = "CRITICAL";
                    action = $"Only {daysLeft} days of stock at current velocity ({velocity:F1}/day).";
                    sugQty = (int)(velocity * 45);
                }
                else if (p.MinStockLevel > 0 && p.StockQuantity <= p.MinStockLevel)
                {
                    type   = "BUY";
                    action = "Below minimum threshold — reorder to maintain safety stock.";
                    sugQty = (int)Math.Max(velocity * 30, p.MinStockLevel * 2);
                }
                else if (daysLeft <= 14 && velocity > 0)
                {
                    type   = "BUY";
                    action = $"{daysLeft} days of stock left — order soon to avoid stockout.";
                    sugQty = (int)(velocity * 30);
                }
                else if (moves.Count == 0 && p.StockQuantity > 50)
                {
                    type   = "DEADSTOCK";
                    action = "No outbound movements in 60 days — consider markdown or return.";
                }
                else if (p.MinStockLevel > 0 && p.StockQuantity > p.MinStockLevel * 8 && velocity > 0)
                {
                    type   = "REDUCE";
                    action = $"Stock covers {daysLeft} days — reduce next order quantity.";
                }

                if (type == null) continue;

                recs.Add(new StockRecommendation
                {
                    Type           = type,
                    ProductName    = p.ProductName,
                    Category       = p.Category?.CategoryName ?? "—",
                    ForecastMethod = method,
                    CurrentStock   = p.StockQuantity,
                    DailyAvgSales  = Math.Round(velocity, 2),
                    DaysOfStock    = daysLeft,
                    SuggestedQty   = sugQty,
                    PotentialValue = sugQty * p.SalePrice,
                    Action         = action,
                    Priority       = type == "CRITICAL" ? "high" : type == "BUY" ? "medium" : "low"
                });
            }

            return recs
                .OrderBy(r => r.Type switch { "CRITICAL" => 0, "BUY" => 1, "REDUCE" => 2, _ => 3 })
                .ThenByDescending(r => r.PotentialValue)
                .Take(30).ToList();
        }

        // ══════════════════════════════════════════════════════════════
        // 3. MÜŞTERİ SEGMENTASYONU — K-Means (RFM)
        // ══════════════════════════════════════════════════════════════

        public List<CustomerSegment> SegmentCustomers(
            List<Order> completedOrders,
            DateTime now)
        {
            var customers = completedOrders
                .Where(o => o.CustomerId != null && o.Customer != null)
                .GroupBy(o => new { o.CustomerId, Name = o.Customer!.FullName })
                .Select(g =>
                {
                    var orders = g.ToList();
                    return new CustomerRfm
                    {
                        CustomerName = g.Key.Name,
                        Recency      = (float)(now - orders.Max(o => o.CreatedAt)).TotalDays,
                        Frequency    = (float)orders.Count,
                        Monetary     = (float)(double)orders.Sum(o => o.TotalPrice)
                    };
                }).ToList();

            if (customers.Count < 4)
                return RfmFallback(customers);

            try
            {
                var dataView = _ml.Data.LoadFromEnumerable(customers);
                int k        = Math.Min(4, customers.Count);

                var pipeline = _ml.Transforms
                    .Concatenate("Features",
                        nameof(CustomerRfm.Recency),
                        nameof(CustomerRfm.Frequency),
                        nameof(CustomerRfm.Monetary))
                    .Append(_ml.Transforms.NormalizeMinMax("Features"))
                    .Append(_ml.Clustering.Trainers.KMeans(
                        featureColumnName: "Features",
                        numberOfClusters:  k));

                var model      = pipeline.Fit(dataView);
                var predicted  = model.Transform(dataView);
                var clusterIds = _ml.Data
                    .CreateEnumerable<ClusterResult>(predicted, reuseRowObject: false)
                    .Select(c => c.PredictedLabel)
                    .ToList();

                var clusterScores = clusterIds
                    .Select((clusterId, i) => (clusterId, c: customers[i]))
                    .GroupBy(x => x.clusterId)
                    .ToDictionary(
                        g => g.Key,
                        g =>
                        {
                            var ms = g.Select(x => x.c).ToList();
                            return -ms.Average(c => c.Recency)
                                   + ms.Average(c => c.Frequency) * 10
                                   + ms.Average(c => c.Monetary) / 50;
                        });

                string[] labels = { "Champions", "Loyal", "Active", "At-Risk" };
                var labelMap = clusterScores
                    .OrderByDescending(kv => kv.Value)
                    .Select((kv, i) => (kv.Key, Label: labels[Math.Min(i, labels.Length - 1)]))
                    .ToDictionary(x => x.Key, x => x.Label);

                return customers
                    .Select((c, i) => new CustomerSegment
                    {
                        CustomerName = c.CustomerName,
                        Segment      = labelMap.TryGetValue(clusterIds[i], out var seg) ? seg : "Active",
                        Recency      = (int)c.Recency,
                        Frequency    = (int)c.Frequency,
                        Monetary     = (decimal)c.Monetary
                    })
                    .OrderBy(s => s.Segment switch
                    {
                        "Champions" => 0, "Loyal" => 1, "Active" => 2, _ => 3
                    }).ToList();
            }
            catch
            {
                return RfmFallback(customers);
            }
        }

        // ══════════════════════════════════════════════════════════════
        // 4. STOK TÜKENİM UYARILARI
        // ══════════════════════════════════════════════════════════════

        public List<DepletionWarning> BuildDepletionWarnings(
            List<Product> products,
            List<StockMovement> movements,
            DateTime now)
        {
            var cutoff = now.AddDays(-60);
            var outMov = movements.Where(m => m.Type == "OUT" && m.CreatedAt >= cutoff).ToList();

            var result = new List<DepletionWarning>();
            foreach (var p in products.Where(p => p.StockQuantity > 0))
            {
                var moves = outMov
                    .Where(m => m.ProductId == p.ProductId)
                    .OrderBy(m => m.CreatedAt).ToList();

                if (!moves.Any()) continue;

                var (velocity, _) = EstimateVelocity(moves, now);
                if (velocity <= 0) continue;

                int daysLeft = (int)(p.StockQuantity / velocity);
                if (daysLeft > 30) continue;

                result.Add(new DepletionWarning
                {
                    ProductName            = p.ProductName,
                    Category               = p.Category?.CategoryName ?? "—",
                    DailyAvgOut            = Math.Round(velocity, 2),
                    EstimatedDepletionDate = now.AddDays(daysLeft).ToString("dd MMM"),
                    DaysLeft               = daysLeft,
                    Urgency                = daysLeft <= 5 ? "critical"
                                           : daysLeft <= 14 ? "warning" : "notice"
                });
            }

            return result.OrderBy(w => w.DaysLeft).Take(10).ToList();
        }

        // ══════════════════════════════════════════════════════════════
        // PRIVATE HELPERS
        // ══════════════════════════════════════════════════════════════

        private (decimal velocity, string method) EstimateVelocity(
            List<StockMovement> moves, DateTime now)
        {
            if (!moves.Any()) return (0m, "Historical");

            if (moves.Count >= 10)
            {
                try
                {
                    var earliest  = moves.Min(m => m.CreatedAt).Date;
                    var totalDays = Math.Max(7, (int)(now.Date - earliest).TotalDays + 1);

                    var series = Enumerable.Range(0, totalDays).Select(i =>
                    {
                        var date = earliest.AddDays(i);
                        return new TsPoint
                        {
                            Value = (float)moves
                                .Where(m => m.CreatedAt.Date == date)
                                .Sum(m => m.Quantity)
                        };
                    }).ToList();

                    var dataView   = _ml.Data.LoadFromEnumerable(series);
                    int windowSize = Math.Max(2, Math.Min(7, series.Count / 4));

                    var pipeline = _ml.Forecasting.ForecastBySsa(
                        outputColumnName:           "Forecast",
                        inputColumnName:            "Value",
                        windowSize:                 windowSize,
                        seriesLength:               series.Count,
                        trainSize:                  series.Count,
                        horizon:                    7,
                        confidenceLevel:            0.95f,
                        confidenceLowerBoundColumn: "LowerBound",
                        confidenceUpperBoundColumn: "UpperBound");

                    var fittedModel = pipeline.Fit(dataView);
                    var engine      = fittedModel.CreateTimeSeriesEngine<TsPoint, TsForecastOutput>(_ml);
                    var output      = engine.Predict();
                    var avg         = (decimal)output.Forecast.Average();
                    return (Math.Max(0m, avg), "ML.NET SSA");
                }
                catch { /* fallthrough to simpler method */ }
            }

            if (moves.Count >= 3)
            {
                var days  = Math.Max(1.0, (now.Date - moves.Min(m => m.CreatedAt).Date).TotalDays);
                var total = moves.Sum(m => m.Quantity);
                return ((decimal)(total / days), "Trend-Adjusted");
            }

            var hDays  = Math.Max(1.0, (now.Date - moves.Min(m => m.CreatedAt).Date).TotalDays);
            var hTotal = moves.Sum(m => m.Quantity);
            return (hTotal / (decimal)hDays, "Historical");
        }

        private static void AppendFlatForecast(
            List<ForecastPoint> result, DateTime now, int horizonDays, double avg)
        {
            var noise = (decimal)avg * 0.1m;
            for (int i = 1; i <= horizonDays; i++)
                result.Add(new ForecastPoint
                {
                    Date       = now.Date.AddDays(i).ToString("dd MMM"),
                    Forecast   = Math.Max(0m, (decimal)avg),
                    UpperBound = Math.Max(0m, (decimal)avg + noise),
                    LowerBound = Math.Max(0m, (decimal)avg - noise),
                    IsForecast = true
                });
        }

        private static decimal Clamp(float v) =>
            Math.Max(0m, Math.Round((decimal)v, 0));

        private static List<CustomerSegment> RfmFallback(List<CustomerRfm> customers) =>
            customers.Select(c =>
            {
                var seg = (c.Recency <= 30 && c.Frequency >= 3 && c.Monetary >= 500) ? "Champions"
                        : (c.Recency <= 60 && c.Frequency >= 2)                      ? "Loyal"
                        : c.Recency <= 30                                             ? "Active"
                        : (c.Recency > 90 && c.Frequency >= 2)                       ? "At-Risk"
                        : "Lost";
                return new CustomerSegment
                {
                    CustomerName = c.CustomerName,
                    Segment      = seg,
                    Recency      = (int)c.Recency,
                    Frequency    = (int)c.Frequency,
                    Monetary     = (decimal)c.Monetary
                };
            })
            .OrderBy(s => s.Segment switch
            {
                "Champions" => 0, "Loyal" => 1, "Active" => 2, "At-Risk" => 3, _ => 4
            }).ToList();

        // ── ML.NET iç sınıflar ─────────────────────────────────────────

        private class TsPoint
        {
            public float Value { get; set; }
        }

        private class TsForecastOutput
        {
            [ColumnName("Forecast")]
            public float[] Forecast { get; set; } = Array.Empty<float>();

            [ColumnName("LowerBound")]
            public float[] LowerBound { get; set; } = Array.Empty<float>();

            [ColumnName("UpperBound")]
            public float[] UpperBound { get; set; } = Array.Empty<float>();
        }

        private class CustomerRfm
        {
            public string CustomerName { get; set; } = "";
            public float  Recency      { get; set; }
            public float  Frequency    { get; set; }
            public float  Monetary     { get; set; }
        }

        private class ClusterResult
        {
            [ColumnName("PredictedLabel")]
            public uint PredictedLabel { get; set; }
        }
    }
}
