using ChipBottom.ChipCore.Market;
using ChipBottom.ChipCore.Screen;
using Microsoft.Data.Sqlite;

namespace ChipBottom.Data.Sqlite;

/// <summary>
/// Local store for daily bars, cached quotes, and the last screen list.
/// Path: LocalApplicationData/ChipBottom/chipbottom.db
/// </summary>
public sealed class MarketDatabase : IDisposable
{
    public const string PresetId = "2026-12-10-prelaunch-le15";

    private readonly SqliteConnection _connection;

    public MarketDatabase(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        _connection = new SqliteConnection($"Data Source={path}");
        _connection.Open();
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = """
            PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS bars (
              code TEXT NOT NULL,
              date TEXT NOT NULL,
              open REAL NOT NULL,
              high REAL NOT NULL,
              low REAL NOT NULL,
              close REAL NOT NULL,
              volume REAL NOT NULL,
              turnover REAL NOT NULL,
              amount REAL NOT NULL,
              PRIMARY KEY (code, date)
            );
            CREATE TABLE IF NOT EXISTS quotes (
              code TEXT PRIMARY KEY,
              name TEXT NOT NULL,
              last REAL,
              change_pct REAL,
              turnover REAL,
              volume_ratio REAL,
              circ_mcap_yi REAL,
              total_mcap_yi REAL,
              change5_pct REAL,
              updated_utc TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS screen_runs (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              preset TEXT NOT NULL,
              created_utc TEXT NOT NULL,
              summary TEXT NOT NULL,
              row_count INTEGER NOT NULL,
              pass_count INTEGER NOT NULL
            );
            CREATE TABLE IF NOT EXISTS screen_rows (
              run_id INTEGER NOT NULL,
              code TEXT NOT NULL,
              name TEXT NOT NULL,
              board TEXT NOT NULL,
              close REAL NOT NULL,
              mcap REAL,
              turnover REAL,
              volume_ratio REAL,
              peak REAL,
              px_vs_peak REAL,
              peak_pos REAL,
              low_mass REAL,
              conc90 REAL,
              band TEXT NOT NULL,
              passed INTEGER NOT NULL,
              score REAL NOT NULL,
              annotation TEXT NOT NULL,
              detail TEXT NOT NULL,
              PRIMARY KEY (run_id, code)
            );
            """;
        cmd.ExecuteNonQuery();
    }

    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ChipBottom",
        "chipbottom.db");

    public IReadOnlyList<DailyBar> GetBars(string code)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = """
            SELECT date, open, high, low, close, volume, turnover, amount
            FROM bars WHERE code = $code ORDER BY date
            """;
        cmd.Parameters.AddWithValue("$code", StockCode.Normalize(code));
        using var reader = cmd.ExecuteReader();
        var bars = new List<DailyBar>();
        while (reader.Read())
        {
            bars.Add(new DailyBar(
                DateOnly.Parse(reader.GetString(0)),
                reader.GetDouble(1),
                reader.GetDouble(2),
                reader.GetDouble(3),
                reader.GetDouble(4),
                reader.GetDouble(5),
                reader.GetDouble(6),
                reader.GetDouble(7)));
        }
        return bars;
    }

    public void UpsertBars(string code, IReadOnlyList<DailyBar> bars)
    {
        code = StockCode.Normalize(code);
        using var tx = _connection.BeginTransaction();
        using var cmd = _connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO bars(code, date, open, high, low, close, volume, turnover, amount)
            VALUES ($code, $date, $open, $high, $low, $close, $volume, $turnover, $amount)
            ON CONFLICT(code, date) DO UPDATE SET
              open = excluded.open,
              high = excluded.high,
              low = excluded.low,
              close = excluded.close,
              volume = excluded.volume,
              turnover = excluded.turnover,
              amount = excluded.amount
            """;
        var date = cmd.CreateParameter();
        date.ParameterName = "$date";
        var open = cmd.CreateParameter();
        open.ParameterName = "$open";
        var high = cmd.CreateParameter();
        high.ParameterName = "$high";
        var low = cmd.CreateParameter();
        low.ParameterName = "$low";
        var close = cmd.CreateParameter();
        close.ParameterName = "$close";
        var volume = cmd.CreateParameter();
        volume.ParameterName = "$volume";
        var turnover = cmd.CreateParameter();
        turnover.ParameterName = "$turnover";
        var amount = cmd.CreateParameter();
        amount.ParameterName = "$amount";
        cmd.Parameters.AddWithValue("$code", code);
        cmd.Parameters.Add(date);
        cmd.Parameters.Add(open);
        cmd.Parameters.Add(high);
        cmd.Parameters.Add(low);
        cmd.Parameters.Add(close);
        cmd.Parameters.Add(volume);
        cmd.Parameters.Add(turnover);
        cmd.Parameters.Add(amount);
        foreach (var bar in bars)
        {
            date.Value = bar.Date.ToString("yyyy-MM-dd");
            open.Value = bar.Open;
            high.Value = bar.High;
            low.Value = bar.Low;
            close.Value = bar.Close;
            volume.Value = bar.Volume;
            turnover.Value = bar.TurnoverPercent;
            amount.Value = bar.Amount;
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public void UpsertQuotes(IEnumerable<SpotQuote> quotes)
    {
        var now = DateTime.UtcNow.ToString("o");
        using var tx = _connection.BeginTransaction();
        using var cmd = _connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO quotes(code, name, last, change_pct, turnover, volume_ratio, circ_mcap_yi, total_mcap_yi, change5_pct, updated_utc)
            VALUES ($code, $name, $last, $change, $turnover, $lb, $mcap, $total, $c5, $updated)
            ON CONFLICT(code) DO UPDATE SET
              name = excluded.name,
              last = excluded.last,
              change_pct = excluded.change_pct,
              turnover = excluded.turnover,
              volume_ratio = excluded.volume_ratio,
              circ_mcap_yi = excluded.circ_mcap_yi,
              total_mcap_yi = excluded.total_mcap_yi,
              change5_pct = excluded.change5_pct,
              updated_utc = excluded.updated_utc
            """;
        cmd.Parameters.Add("$code", SqliteType.Text);
        cmd.Parameters.Add("$name", SqliteType.Text);
        cmd.Parameters.Add("$last", SqliteType.Real);
        cmd.Parameters.Add("$change", SqliteType.Real);
        cmd.Parameters.Add("$turnover", SqliteType.Real);
        cmd.Parameters.Add("$lb", SqliteType.Real);
        cmd.Parameters.Add("$mcap", SqliteType.Real);
        cmd.Parameters.Add("$total", SqliteType.Real);
        cmd.Parameters.Add("$c5", SqliteType.Real);
        cmd.Parameters.AddWithValue("$updated", now);
        foreach (var quote in quotes)
        {
            var code = StockCode.Normalize(quote.Code);
            if (code.Length != 6)
                continue;
            cmd.Parameters["$code"].Value = code;
            cmd.Parameters["$name"].Value = quote.Name ?? "";
            cmd.Parameters["$last"].Value = Db(quote.Last);
            cmd.Parameters["$change"].Value = Db(quote.ChangePercent);
            cmd.Parameters["$turnover"].Value = Db(quote.TurnoverPercent);
            cmd.Parameters["$lb"].Value = Db(quote.VolumeRatio);
            cmd.Parameters["$mcap"].Value = Db(quote.CircMarketCapYi);
            cmd.Parameters["$total"].Value = Db(quote.TotalMarketCapYi);
            cmd.Parameters["$c5"].Value = Db(quote.Change5Percent);
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public IReadOnlyList<SpotQuote> LoadQuotes()
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = """
            SELECT code, name, last, change_pct, turnover, volume_ratio, circ_mcap_yi, total_mcap_yi, change5_pct
            FROM quotes ORDER BY code
            """;
        using var reader = cmd.ExecuteReader();
        var rows = new List<SpotQuote>();
        while (reader.Read())
        {
            rows.Add(new SpotQuote
            {
                Code = reader.GetString(0),
                Name = reader.GetString(1),
                Last = ReadNullable(reader, 2),
                ChangePercent = ReadNullable(reader, 3),
                TurnoverPercent = ReadNullable(reader, 4),
                VolumeRatio = ReadNullable(reader, 5),
                CircMarketCapYi = ReadNullable(reader, 6),
                TotalMarketCapYi = ReadNullable(reader, 7),
                Change5Percent = ReadNullable(reader, 8),
            });
        }
        return rows;
    }

    public void SaveSnapshot(string summary, IReadOnlyList<ScreenEvaluation> rows)
    {
        using var tx = _connection.BeginTransaction();
        using var run = _connection.CreateCommand();
        run.Transaction = tx;
        run.CommandText = """
            INSERT INTO screen_runs(preset, created_utc, summary, row_count, pass_count)
            VALUES ($preset, $created, $summary, $rows, $pass);
            SELECT last_insert_rowid();
            """;
        run.Parameters.AddWithValue("$preset", PresetId);
        run.Parameters.AddWithValue("$created", DateTime.UtcNow.ToString("o"));
        run.Parameters.AddWithValue("$summary", summary);
        run.Parameters.AddWithValue("$rows", rows.Count);
        run.Parameters.AddWithValue("$pass", rows.Count(row => row.PassTight));
        var id = (long)(run.ExecuteScalar() ?? 0L);

        using var cmd = _connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO screen_rows(run_id, code, name, board, close, mcap, turnover, volume_ratio, peak, px_vs_peak, peak_pos, low_mass, conc90, band, passed, score, annotation, detail)
            VALUES ($run, $code, $name, $board, $close, $mcap, $turnover, $lb, $peak, $px, $pos, $low, $c90, $band, $passed, $score, $note, $detail)
            """;
        cmd.Parameters.AddWithValue("$run", id);
        cmd.Parameters.Add("$code", SqliteType.Text);
        cmd.Parameters.Add("$name", SqliteType.Text);
        cmd.Parameters.Add("$board", SqliteType.Text);
        cmd.Parameters.Add("$close", SqliteType.Real);
        cmd.Parameters.Add("$mcap", SqliteType.Real);
        cmd.Parameters.Add("$turnover", SqliteType.Real);
        cmd.Parameters.Add("$lb", SqliteType.Real);
        cmd.Parameters.Add("$peak", SqliteType.Real);
        cmd.Parameters.Add("$px", SqliteType.Real);
        cmd.Parameters.Add("$pos", SqliteType.Real);
        cmd.Parameters.Add("$low", SqliteType.Real);
        cmd.Parameters.Add("$c90", SqliteType.Real);
        cmd.Parameters.Add("$band", SqliteType.Text);
        cmd.Parameters.Add("$passed", SqliteType.Integer);
        cmd.Parameters.Add("$score", SqliteType.Real);
        cmd.Parameters.Add("$note", SqliteType.Text);
        cmd.Parameters.Add("$detail", SqliteType.Text);
        foreach (var row in rows)
        {
            cmd.Parameters["$code"].Value = row.Code;
            cmd.Parameters["$name"].Value = row.Name;
            cmd.Parameters["$board"].Value = row.Board;
            cmd.Parameters["$close"].Value = row.Close;
            cmd.Parameters["$mcap"].Value = Db(row.CircMarketCapYi);
            cmd.Parameters["$turnover"].Value = Db(row.TurnoverPercent);
            cmd.Parameters["$lb"].Value = Db(row.VolumeRatio);
            cmd.Parameters["$peak"].Value = Db(row.StoredPeak ?? row.Cyq?.Peak);
            cmd.Parameters["$px"].Value = Db(row.StoredVsPeak ?? row.Cyq?.PriceVsPeakPercent);
            cmd.Parameters["$pos"].Value = Db(row.StoredPeakPos ?? row.Cyq?.PeakPosition);
            cmd.Parameters["$low"].Value = Db(row.StoredLowMass ?? row.Cyq?.LowMass40);
            cmd.Parameters["$c90"].Value = Db(row.StoredConc90 ?? row.Cyq?.Conc90);
            cmd.Parameters["$band"].Value = row.Band;
            cmd.Parameters["$passed"].Value = row.PassTight ? 1 : 0;
            cmd.Parameters["$score"].Value = row.Score;
            cmd.Parameters["$note"].Value = string.Join("；", row.Annotations);
            cmd.Parameters["$detail"].Value = row.PassTight ? "通过紧规则" : string.Join("；", row.FailReasons);
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public (string Summary, IReadOnlyList<ScreenEvaluation> Rows) LoadLatestSnapshot()
    {
        using var run = _connection.CreateCommand();
        run.CommandText = "SELECT id, summary FROM screen_runs ORDER BY id DESC LIMIT 1";
        using var reader = run.ExecuteReader();
        if (!reader.Read())
            return ("", []);
        var id = reader.GetInt64(0);
        var summary = reader.GetString(1);
        reader.Close();

        using var cmd = _connection.CreateCommand();
        cmd.CommandText = """
            SELECT code, name, board, close, mcap, turnover, volume_ratio, peak, px_vs_peak, peak_pos, low_mass, conc90, band, passed, score, annotation, detail
            FROM screen_rows WHERE run_id = $id ORDER BY passed DESC, score DESC, code
            """;
        cmd.Parameters.AddWithValue("$id", id);
        using var rows = cmd.ExecuteReader();
        var list = new List<ScreenEvaluation>();
        while (rows.Read())
        {
            var note = rows.GetString(15);
            var detail = rows.GetString(16);
            var passed = rows.GetInt32(13) != 0;
            list.Add(new ScreenEvaluation
            {
                Code = rows.GetString(0),
                Name = rows.GetString(1),
                Board = rows.GetString(2),
                HasChip = true,
                Close = rows.GetDouble(3),
                CircMarketCapYi = ReadNullable(rows, 4),
                TurnoverPercent = ReadNullable(rows, 5),
                VolumeRatio = ReadNullable(rows, 6),
                StoredPeak = ReadNullable(rows, 7),
                StoredVsPeak = ReadNullable(rows, 8),
                StoredPeakPos = ReadNullable(rows, 9),
                StoredLowMass = ReadNullable(rows, 10),
                StoredConc90 = ReadNullable(rows, 11),
                Band = rows.GetString(12),
                PassTight = passed,
                Score = rows.GetDouble(14),
                Annotations = string.IsNullOrWhiteSpace(note) ? [] : note.Split('；'),
                FailReasons = passed || string.IsNullOrWhiteSpace(detail) ? [] : detail.Split('；'),
            });
        }
        return (summary, list);
    }

    public void Dispose() => _connection.Dispose();

    private static object Db(double? value) => value is double number && double.IsFinite(number) ? number : DBNull.Value;

    private static double? ReadNullable(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetDouble(ordinal);
}
