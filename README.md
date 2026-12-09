# POS UMKM

Aplikasi kasir tunai untuk UMKM. Produk, pengaturan, dan transaksi disimpan secara lokal di SQLite, tanpa akun atau server.

## Cara mencoba

1. Ekstrak seluruh isi `POS-UMKM-v1.0.0-win-x64.zip` ke folder biasa. Jangan jalankan aplikasi langsung dari dalam ZIP.
2. Buka `POS.UMKM.exe` di Windows 10 versi 2004 atau lebih baru, atau Windows 11 (x64). Paket ini menyertakan runtime .NET dan Windows App SDK.
3. Klik produk contoh di **Kasir** atau fokuskan kotak pencarian, masukkan barcode (misalnya `8990000000011`), lalu tekan Enter. Pemindai USB yang bekerja seperti keyboard harus mengirim Enter. Tombol **Scan gambar** membaca barcode dari file gambar.
4. Atur jumlah atau diskon per barang dan diskon transaksi. Klik **Bayar**, masukkan nominal uang tunai tanpa titik atau koma, lalu klik **Selesai**. Simpan struk sebagai `.txt` atau cetak dengan printer POS yang sudah dipilih.

- **Produk**: tambah, ubah, dan hapus produk (termasuk produk contoh), serta simpan kategori, harga, barcode, dan foto opsional.
- **Laporan**: lihat penjualan harian, lima produk terlaris berdasarkan jumlah terjual, dan riwayat transaksi; pilih tanggal lain untuk membuka struk lama.
- **Pengaturan**: atur nama dan logo toko, cari dan uji printer yang kompatibel dengan Windows POS, atau buat dan pulihkan cadangan SQLite. Pemulihan mengganti data yang sedang digunakan.

Data untuk versi ZIP berada di `%LOCALAPPDATA%\POS.UMKM\pos.sqlite`. Gunakan menu **Buat cadangan** sebelum mengganti komputer atau pindah ke versi MSIX.

## Build dan tes

Gunakan Windows x64, .NET 10 SDK, dan akses ke NuGet.org. Jalankan dari direktori repositori di PowerShell:

```powershell
dotnet test .\POS.UMKM.Tests -c Release
dotnet publish .\POS.UMKM -c Release -p:Platform=x64 -o .\artifacts\publish
Compress-Archive -Path .\artifacts\publish\* -DestinationPath .\artifacts\POS-UMKM-v1.0.0-win-x64.zip
```

## Paket Microsoft Store

Buat paket MSIX x64 lokal (tanpa tanda tangan):

```powershell
dotnet build .\POS.UMKM -c Release -p:Platform=x64 -p:WindowsPackageType=MSIX -p:GenerateAppxPackageOnBuild=true -p:AppxBundle=Never
```

Paket dibuat di `POS.UMKM\AppPackages`. Sebelum mengirim ke Microsoft Store, reservasi aplikasi di Partner Center dan sesuaikan nama paket, penerbit, dan nama tampilan dengan identitas yang diberikan di `POS.UMKM\Package.appxmanifest`. Untuk instalasi langsung di luar Store, tanda tangani MSIX dengan sertifikat yang dipercaya perangkat. Untuk mencoba tanpa sertifikat, gunakan versi ZIP.
