<p align="center"><img src="assets/logo.png" width="128" alt="Logo"></p>

# JPG ke PDF (Tanpa Kompres)

Aplikasi Windows untuk mengubah JPG menjadi PDF **tanpa kompres ulang**. Data JPG disisipkan utuh, sehingga resolusi dan kualitas tetap sama dan ukuran PDF hampir sama dengan JPG aslinya.

## Fitur
- Seret dan lepas banyak file sekaligus
- Atur urutan halaman
- Gabung jadi satu PDF, atau satu PDF per gambar
- Mengikuti orientasi EXIF foto HP
- Berjalan offline, file tidak diunggah ke mana pun

## Cara pakai
1. Unduh `JPG_ke_PDF.exe` dari halaman **Releases**.
2. Jalankan, lalu tambahkan file JPG.
3. Klik **BUAT PDF**.

Butuh Windows dengan .NET Framework 4.x. Karena aplikasi belum ditandatangani, SmartScreen mungkin muncul.

Tersedia juga `JPG_ke_PDF.bat`, versi PowerShell dengan tampilan sederhana.

## Build sendiri
Klik dua kali `build.bat`. Compiler bawaan .NET Framework sudah cukup.

## Batasan
- Hanya JPG/JPEG 8-bit (baseline atau progressive)
- Jika DPI tidak tercatat, dipakai 96 DPI

## Lisensi
Kode berlisensi MIT, lihat `LICENSE`. Logo tidak termasuk dalam lisensi tersebut.
