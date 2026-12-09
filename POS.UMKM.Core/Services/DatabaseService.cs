using System.Globalization;
using Microsoft.Data.Sqlite;
using PosUmkm.Core.Models;

namespace PosUmkm.Core.Services;

public sealed class DatabaseService(string path)
{
    private const int SchemaVersion = 1;
    private const int ApplicationId = 0x504F5355;

    public void Initialize()
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var versionCommand = Command(db, tx, "PRAGMA user_version");
        long version = (long)versionCommand.ExecuteScalar()!;
        if (version == 0)
        {
            using var schema = Command(db, tx, """
                CREATE TABLE products (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    name TEXT NOT NULL, price INTEGER NOT NULL CHECK (price >= 0),
                    category TEXT NOT NULL, barcode TEXT UNIQUE, photo BLOB
                );
                CREATE TABLE settings (
                    id INTEGER PRIMARY KEY CHECK (id = 1),
                    name TEXT NOT NULL, logo BLOB, printer_id TEXT
                );
                CREATE TABLE sales (
                    id INTEGER PRIMARY KEY AUTOINCREMENT, sold_at TEXT NOT NULL,
                    sale_day TEXT NOT NULL, shop_name TEXT NOT NULL,
                    cart_discount INTEGER NOT NULL, total INTEGER NOT NULL, cash INTEGER NOT NULL
                );
                CREATE INDEX sales_day ON sales (sale_day, id);
                CREATE TABLE sale_lines (
                    id INTEGER PRIMARY KEY, sale_id INTEGER NOT NULL REFERENCES sales(id),
                    product_id INTEGER NOT NULL, name TEXT NOT NULL, quantity INTEGER NOT NULL,
                    unit_price INTEGER NOT NULL, unit_discount INTEGER NOT NULL
                );
                CREATE INDEX sale_lines_sale ON sale_lines (sale_id);
                INSERT INTO settings (id, name) VALUES (1, 'Warung Kita');
                INSERT INTO products (name, price, category, barcode) VALUES
                    ('Kopi Susu', 15000, 'Minuman', '8990000000011'),
                    ('Es Teh', 5000, 'Minuman', '8990000000028'),
                    ('Nasi Goreng', 22000, 'Makanan', '8990000000035'),
                    ('Roti Bakar', 12000, 'Makanan', '8990000000042'),
                    ('Keripik Pisang', 10000, 'Camilan', '8990000000059'),
                    ('Air Mineral', 4000, 'Minuman', '8990000000066');
                """);
            schema.ExecuteNonQuery();
            using var identity = Command(db, tx, $"PRAGMA user_version = {SchemaVersion}; PRAGMA application_id = {ApplicationId};");
            identity.ExecuteNonQuery();
        }
        else
        {
            CheckIdentity(db, tx);
        }
        tx.Commit();
    }

    public IReadOnlyList<Product> GetProducts()
    {
        using var db = Open();
        using var command = Command(db, null, "SELECT id, name, price, category, barcode, photo FROM products ORDER BY id");
        using var reader = command.ExecuteReader();
        var products = new List<Product>();
        while (reader.Read())
            products.Add(new Product(reader.GetInt64(0), reader.GetString(1), reader.GetInt64(2),
                reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4), Bytes(reader, 5)));
        return products;
    }

    public void SaveProduct(Product product)
    {
        if (string.IsNullOrWhiteSpace(product.Name) || string.IsNullOrWhiteSpace(product.Category) || product.Price < 0)
            throw new ArgumentException("Isi nama, kategori, dan harga barang yang valid.");

        using var db = Open();
        using var command = Command(db, null, product.Id == 0
            ? "INSERT INTO products (name, price, category, barcode, photo) VALUES ($name, $price, $category, $barcode, $photo)"
            : "UPDATE products SET name=$name, price=$price, category=$category, barcode=$barcode, photo=$photo WHERE id=$id",
            ("$name", product.Name.Trim()), ("$price", product.Price), ("$category", product.Category.Trim()),
            ("$barcode", string.IsNullOrWhiteSpace(product.Barcode) ? null : product.Barcode.Trim()), ("$photo", product.Photo));
        if (product.Id != 0)
            command.Parameters.AddWithValue("$id", product.Id);
        try
        {
            command.ExecuteNonQuery();
        }
        catch (SqliteException ex) when (ex.SqliteExtendedErrorCode == 2067)
        {
            throw new ArgumentException("Barcode sudah digunakan produk lain.", ex);
        }
    }

    public void DeleteProduct(long id)
    {
        using var db = Open();
        using var command = Command(db, null, "DELETE FROM products WHERE id=$id", ("$id", id));
        command.ExecuteNonQuery();
    }

    public ShopSettings GetSettings()
    {
        using var db = Open();
        using var command = Command(db, null, "SELECT name, logo, printer_id FROM settings WHERE id=1");
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            throw new InvalidDataException("Pengaturan toko tidak ditemukan.");
        return new ShopSettings(reader.GetString(0), Bytes(reader, 1), reader.IsDBNull(2) ? null : reader.GetString(2));
    }

    public void SaveSettings(ShopSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.Name))
            throw new ArgumentException("Nama toko tidak boleh kosong.");
        using var db = Open();
        using var command = Command(db, null,
            "UPDATE settings SET name=$name, logo=$logo, printer_id=$printer WHERE id=1",
            ("$name", settings.Name.Trim()), ("$logo", settings.Logo), ("$printer", settings.PrinterId));
        command.ExecuteNonQuery();
    }

    public Sale RecordSale(IReadOnlyList<CartItem> items, long discount, long cash, DateTimeOffset soldAt,
        bool requireUnchangedPrices = false)
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var settings = Command(db, tx, "SELECT name FROM settings WHERE id=1");
        using var catalog = Command(db, tx, "SELECT name, price FROM products WHERE id=$id", ("$id", 0L));
        var currentItems = new List<CartItem>(items.Count);
        foreach (var item in items)
        {
            catalog.Parameters["$id"].Value = item.Product.Id;
            using var reader = catalog.ExecuteReader();
            if (!reader.Read())
                throw new InvalidOperationException($"{item.Product.Name} sudah dihapus. Tutup pembayaran dan buka kembali Kasir untuk memperbarui keranjang.");
            long price = reader.GetInt64(1);
            if (requireUnchangedPrices && item.Product.Price != price)
                throw new InvalidOperationException($"Harga {item.Product.Name} berubah. Tutup pembayaran dan buka kembali Kasir untuk memeriksa total baru.");
            currentItems.Add(item with { Product = item.Product with { Name = reader.GetString(0), Price = price } });
        }
        var sale = Checkout.Create(currentItems, discount, cash, (string)settings.ExecuteScalar()!, soldAt);
        using var insert = Command(db, tx, """
            INSERT INTO sales (sold_at, sale_day, shop_name, cart_discount, total, cash)
                VALUES ($time, $day, $shop, $discount, $total, $cash) RETURNING id
            """, ("$time", soldAt.ToString("O", CultureInfo.InvariantCulture)),
            ("$day", DayKey(DateOnly.FromDateTime(soldAt.DateTime))), ("$shop", sale.StoreName),
            ("$discount", discount), ("$total", sale.Total), ("$cash", cash));
        long id = (long)insert.ExecuteScalar()!;
        for (int i = 0; i < sale.Lines.Count; i++)
        {
            var line = sale.Lines[i];
            using var command = Command(db, tx, """
                INSERT INTO sale_lines (sale_id, product_id, name, quantity, unit_price, unit_discount)
                    VALUES ($sale, $product, $name, $qty, $price, $discount)
                """, ("$sale", id), ("$product", currentItems[i].Product.Id), ("$name", line.Name),
                ("$qty", line.Quantity), ("$price", line.UnitPrice), ("$discount", line.DiscountPerUnit));
            command.ExecuteNonQuery();
        }
        tx.Commit();
        return sale with { Id = id };
    }

    public Sale? GetSale(long id)
    {
        using var db = Open();
        using var command = Command(db, null, """
            SELECT sold_at, shop_name, cart_discount, total, cash FROM sales WHERE id=$id
            """, ("$id", id));
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            return null;
        var lines = new List<SaleLine>();
        var sale = new Sale(id, Timestamp(reader.GetString(0)), reader.GetString(1), lines,
            reader.GetInt64(2), reader.GetInt64(3), reader.GetInt64(4));
        reader.Close();

        using var detail = Command(db, null, """
            SELECT name, quantity, unit_price, unit_discount FROM sale_lines WHERE sale_id=$id ORDER BY id
            """, ("$id", id));
        using var details = detail.ExecuteReader();
        while (details.Read())
            lines.Add(new SaleLine(details.GetString(0), details.GetInt32(1), details.GetInt64(2), details.GetInt64(3)));
        return sale;
    }

    public DailyReport GetReport(DateOnly day)
    {
        using var db = Open();
        var sales = new List<SaleSummary>();
        var bestSellers = new List<ProductRank>();
        using var summary = Command(db, null, """
            SELECT id, sold_at, total FROM sales WHERE sale_day=$day ORDER BY id DESC
            """, ("$day", DayKey(day)));
        using (var reader = summary.ExecuteReader())
        {
            while (reader.Read())
                sales.Add(new SaleSummary(reader.GetInt64(0), Timestamp(reader.GetString(1)), reader.GetInt64(2)));
        }
        using var ranking = Command(db, null, """
            WITH ranked_lines AS (
                SELECT line.name, line.quantity, line.product_id,
                    ROW_NUMBER() OVER (PARTITION BY line.product_id ORDER BY line.id DESC) AS latest
                FROM sale_lines AS line JOIN sales AS sale ON sale.id=line.sale_id
                WHERE sale.sale_day=$day
            )
            SELECT MAX(CASE WHEN latest=1 THEN name END), SUM(quantity)
            FROM ranked_lines GROUP BY product_id ORDER BY 2 DESC, 1 LIMIT 5
            """, ("$day", DayKey(day)));
        using var products = ranking.ExecuteReader();
        while (products.Read())
            bestSellers.Add(new ProductRank(products.GetString(0), products.GetInt64(1)));
        return new DailyReport(sales.Sum(sale => sale.Total), bestSellers, sales);
    }

    public void Backup(string destination)
    {
        CheckOtherPath(destination);
        using var source = Open();
        using var target = Connect(destination, SqliteOpenMode.ReadWriteCreate);
        source.BackupDatabase(target);
    }

    public void Restore(string backupPath)
    {
        CheckOtherPath(backupPath);
        using var source = Connect(backupPath, SqliteOpenMode.ReadOnly);
        CheckIdentity(source, null);
        using var check = Command(source, null, "PRAGMA quick_check");
        if (!Equals("ok", check.ExecuteScalar()))
            throw new InvalidDataException("Cadangan rusak dan tidak bisa dipulihkan.");
        using var target = Open();
        source.BackupDatabase(target);
    }

    private void CheckOtherPath(string otherPath)
    {
        if (string.Equals(Path.GetFullPath(path), Path.GetFullPath(otherPath), StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Pilih file selain database yang sedang digunakan.");
    }

    private static void CheckIdentity(SqliteConnection db, SqliteTransaction? tx)
    {
        using var version = Command(db, tx, "PRAGMA user_version");
        using var id = Command(db, tx, "PRAGMA application_id");
        if ((long)version.ExecuteScalar()! != SchemaVersion || (long)id.ExecuteScalar()! != ApplicationId)
            throw new InvalidDataException("File bukan database POS UMKM yang kompatibel.");
    }

    private SqliteConnection Open() => Connect(path, SqliteOpenMode.ReadWriteCreate);

    private static SqliteConnection Connect(string file, SqliteOpenMode mode)
    {
        var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = file, Mode = mode, ForeignKeys = true, Pooling = false
        }.ToString());
        try
        {
            db.Open();
            return db;
        }
        catch
        {
            db.Dispose();
            throw;
        }
    }

    private static SqliteCommand Command(SqliteConnection db, SqliteTransaction? tx, string sql,
        params (string Name, object? Value)[] parameters)
    {
        var command = db.CreateCommand();
        command.Transaction = tx;
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }

    private static byte[]? Bytes(SqliteDataReader reader, int column) =>
        reader.IsDBNull(column) ? null : (byte[])reader.GetValue(column);

    private static string DayKey(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static DateTimeOffset Timestamp(string value) => DateTimeOffset.ParseExact(value, "O", CultureInfo.InvariantCulture);
}
