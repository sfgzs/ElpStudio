# EplStudio

**Alat pengembangan desktop visual dengan skrip berbahasa Mandarin** — tulis skrip dalam bahasa Mandarin, seret kontrol untuk membangun antarmuka, dan kompilasi menjadi aplikasi Windows sekali klik.

[![Rilis terbaru](https://img.shields.io/github/v/release/sfgzs/ElpStudio?label=terbaru&color=%232563eb)](https://github.com/sfgzs/ElpStudio/releases/latest)
[![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078d4)](https://github.com/sfgzs/ElpStudio/releases/latest)
[![Bahasa antarmuka](https://img.shields.io/badge/bahasa-%E4%B8%AD%E6%96%87%20%C2%B7%20English%20%C2%B7%20Bahasa-16a34a)](#bahasa-antarmuka)
[![Lisensi](https://img.shields.io/badge/lisensi-gratis%20untuk%20pribadi%20%26%20komersial-eab308)](#lisensi)

<p align="center">
  <img src="docs/images/ui-id.png" alt="Jendela utama EplStudio dalam Bahasa Indonesia" width="920">
</p>

> Repositori ini hanya menerbitkan **paket pembaruan dan pemasang yang siap dijalankan** — bukan kode sumber.
>
> [中文](README.md) · [English](README.en.md)

---

## Apa ini

EplStudio adalah IDE untuk **otomasi industri dan pembuatan alat desktop**. Keputusan desainnya disengaja:

- **Kata kunci berbahasa Mandarin, tanpa perlu menguasai framework** — bahasa EPL memakai penanda Mandarin, antarmuka disusun dengan seret-lepas, build dan paket cukup sekali klik.
- **Terhubung langsung ke perangkat lapangan** — Modbus, Siemens S7, OPC UA, MQTT, EtherNet/IP, serial, CAN, dan lainnya tersedia sebagai komponen; cukup isi parameter di panel properti.
- **Menghasilkan biner Windows sungguhan** — EPL ditranspilasi ke C# lalu dikompilasi Roslyn, menghasilkan EXE/DLL yang dapat didistribusikan, dipasang, dan diperbarui otomatis.

Ini **bukan** alat low-code berbasis browser: desainer, debugger, dan host kompilator berjalan lokal dan bekerja offline.

## Mulai cepat

| Cara | Langkah |
| --- | --- |
| **Pemasang (disarankan)** | Unduh `EplStudio-Setup-x.y.z.exe` → jalankan → setujui lisensi → pilih folder → selesai. Tanpa hak admin; pintasan desktop dan entri uninstall dibuat otomatis |
| **Portabel** | Unduh `EplStudio-x.y.z-win-x64.zip` → **ekstrak seluruh arsip** → jalankan `EplStudio.App.exe` |
| **Pembaruan otomatis** | Di aplikasi: Bantuan → Periksa pembaruan → Unduh dan pasang; berkas diganti setelah keluar lalu aplikasi dijalankan ulang |
| **Persyaratan** | Windows 10 / 11 (x64); runtime .NET sudah disertakan |

Folder pemasangan bawaan: `%LOCALAPPDATA%\Programs\EplStudio`.

## Bahasa antarmuka

Ubah di **Bantuan → Bahasa** antara **简体中文 / English / Bahasa Indonesia** — langsung, tanpa memulai ulang:

<p align="center">
  <img src="docs/images/ui-zh.png" alt="中文界面" width="440">
  <img src="docs/images/ui-en.png" alt="English UI" width="440">
</p>

- Judul jendela, menu, toolbar, panel, tombol, dan tooltip diterjemahkan saat itu juga; pilihan disimpan.
- Kamus ada di `Localization/ui-texts.tsv` (teks Mandarin / Inggris / Indonesia, satu baris per teks). Teks yang belum diterjemahkan tetap Mandarin — tidak pernah kosong atau rusak.
- Nama proyek dan teks kontrol adalah konten pengguna dan tidak diterjemahkan.

## Kemampuan

| Bidang | Rincian |
| --- | --- |
| **Tiga bahasa, satu proyek** | EPL (skrip Mandarin), C#, dan C++ berdampingan; EPL ditranspilasi ke C# lalu dikompilasi |
| **Desainer visual** | Multi-formulir, seret-lepas, panel properti, pohon objek, pratinjau langsung, perataan/distribusi |
| **Kontrol bisnis** | Grid, pohon, grafik, kurva tren, alarm, resep, timer, pemantau berkas, tabel/view basis data |
| **Komunikasi industri** | Modbus TCP/RTU/UDP, Siemens S7, OPC UA, MQTT, EtherNet/IP (CIP), serial, TCP/UDP, WebSocket, CAN, FTP, proksi HTTP |
| **Debug** | Titik henti, langkah masuk/lewati/keluar, tumpukan panggilan, pantauan variabel, log eksekusi, saran perbaikan galat |
| **Paket** | EXE / DLL / konsol / aplikasi web ASP.NET Core sekali klik; pembaruan mandiri bawaan |
| **Bantuan AI** | Asisten kode AI dan desainer formulir AI: DeepSeek, Tongyi, Zhipu, Kimi, OpenRouter, Ollama lokal, atau API kompatibel OpenAI. Kunci dienkripsi DPAPI secara lokal |
| **Contoh pembelajaran** | **112** proyek contoh, dari dasar bahasa hingga dasbor industri, multi-formulir, dan lab protokol |

Parameter komunikasi juga dapat diatur dari kode (kode diutamakan daripada panel properti):

```epl
PLC.地址 = "127.0.0.1";
PLC.端口 = 44818;
PLC.超时 = 3000;

如果 PLC.连接() 则
    输出("已连接：" + PLC.读取("D100"))
结束如果
```

## Arsitektur

EPL dikompilasi, bukan diinterpretasi: sumber → lekser/parser → AST → C# → Roslyn → biner .NET. Kompilator berjalan di **proses host terpisah**, sehingga kode pengguna yang bermasalah tidak menjatuhkan IDE.

| Modul | Tanggung jawab |
| --- | --- |
| `EplStudio.App` | Kerangka IDE: desainer, editor, debugger, panel properti, jendela pembaruan (WPF) |
| `EplStudio.Language` | Lekser, parser, AST, transpiler C#, diagnostik |
| `EplStudio.Runtime` | Pustaka runtime: protokol komunikasi, basis data, grafik, berkas dan OS |
| `EplStudio.CompilerHost` | Proses host kompilator terisolasi (net11) |
| `EplStudio.Update` | Pembaruan mandiri: parsing rilis, perbandingan SemVer, verifikasi unduhan, skrip pemasangan |
| `EplStudio.Setup` | Pemasang: pengemasan payload, ekstraksi, pintasan, uninstall |
| `EplStudio.Cli` | Antarmuka build/diagnostik baris perintah |
| `EplStudio.Tests` | Tes unit dan end-to-end |

## Build & terbitkan

```bash
dotnet build src/EplStudio.App/EplStudio.App.csproj -c Release
dotnet publish src/EplStudio.App/EplStudio.App.csproj -c Release -r win-x64 --self-contained true -o out
tools/自动发布工具/Publish.ps1 -PublishVersion 0.1.11
```

`src/Version.props` adalah satu-satunya sumber versi (SemVer 2.0): versi assembly, versi berkas, versi pemasang, dan tag rilis mengikutinya.

## Pembaruan

- Versi terbaru dipilih berdasarkan **SemVer**, bukan tanggal terbit: klien mengambil daftar rilis dan memilih versi stabil tertinggi.
- Unduhan diverifikasi dengan `sha256:` dari aset rilis.
- Rilis dibuat sebagai draf, aset diunggah, lalu dipublikasikan — pengguna tidak pernah melihat rilis tanpa paket.

## Lisensi

Gratis untuk penggunaan pribadi dan komersial; **perangkat lunak yang Anda buat adalah milik Anda**. Rekayasa balik, menjual ulang alat ini, atau menghapus pemberitahuan hak cipta tidak diizinkan. Disediakan "apa adanya" tanpa jaminan.

- Teks lengkap: `LICENSE.txt`
- Pemberitahuan pihak ketiga: `THIRD-PARTY-NOTICES.txt`

## Masukan

Buka [issue](https://github.com/sfgzs/ElpStudio/issues) dengan **versi, langkah, gejala, tangkapan layar/log**. Menu “Bantuan → Buat paket diagnostik” mengekspor log yang sudah disamarkan.
