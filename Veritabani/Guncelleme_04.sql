/* =====================================================================
   GÜNCELLEME 04 – Sürüm 1.0 sonrası
   Mevcut kayıtları silmez. Tekrar çalıştırılabilir. Önce Guncelleme_03.sql çalışmış olmalıdır.
     SSMS     : üstteki listeden veritabanını seçip F5
     sqlcmd   : sqlcmd ... -d SigortaDB -i Guncelleme_04.sql
   (Sıfırdan kurulumda gerek yok: SigortaDB.sql bunları zaten içerir.)
   ===================================================================== */
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO
IF COL_LENGTH(N'dbo.Musteriler', N'TcOzet') IS NULL
BEGIN
    RAISERROR(N'Önce Guncelleme_03.sql çalıştırılmalı ya da yanlış veritabanı seçili.', 16, 1);
    SET NOEXEC ON;
END
GO

/* ---------- 1) Kullanicilar: ad ve soyad ayrı sütunlarda; AdSoyad ikisinden hesaplanır ---------- */
IF COL_LENGTH(N'dbo.Kullanicilar', N'Ad') IS NULL
    ALTER TABLE dbo.Kullanicilar ADD Ad NVARCHAR(80) NULL, Soyad NVARCHAR(50) NULL;
GO
-- Son boşluktan bölünür ("Ayşe Nur Kaya" → "Ayşe Nur" + "Kaya"). Tek kelimeyse soyad boş kalır; uygulama kişiden ister.
IF COLUMNPROPERTY(OBJECT_ID(N'dbo.Kullanicilar'), N'AdSoyad', 'IsComputed') = 0
BEGIN
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    EXEC (N'
        UPDATE k SET Ad = CASE WHEN b.Yer > 0 THEN RTRIM(LEFT(t.Tam, b.Yer - 1)) ELSE t.Tam END,
                     Soyad = CASE WHEN b.Yer > 0 THEN SUBSTRING(t.Tam, b.Yer + 1, 50) ELSE N'''' END
        FROM dbo.Kullanicilar k
        CROSS APPLY (SELECT LTRIM(RTRIM(k.AdSoyad)) AS Tam) t
        CROSS APPLY (SELECT CASE WHEN CHARINDEX(N'' '', t.Tam) > 0 AND CHARINDEX(N'' '', REVERSE(t.Tam)) <= 51
                                 THEN LEN(t.Tam) - CHARINDEX(N'' '', REVERSE(t.Tam)) + 1 ELSE 0 END AS Yer) b;
        ALTER TABLE dbo.Kullanicilar DROP COLUMN AdSoyad;');
    EXEC (N'
        ALTER TABLE dbo.Kullanicilar ALTER COLUMN Ad NVARCHAR(80) NOT NULL;
        ALTER TABLE dbo.Kullanicilar ALTER COLUMN Soyad NVARCHAR(50) NOT NULL;
        ALTER TABLE dbo.Kullanicilar ADD AdSoyad AS (RTRIM(Ad + N'' '' + Soyad));');
    COMMIT;
END
GO

/* ---------- 2) Kullanicilar: zorunlu şifre değişimi ve boşta kilit süresi ---------- */
IF COL_LENGTH(N'dbo.Kullanicilar', N'SifreDegismeli') IS NULL
    ALTER TABLE dbo.Kullanicilar ADD SifreDegismeli BIT NOT NULL CONSTRAINT DF_Kullanicilar_SifreDegismeli DEFAULT (0);
IF COL_LENGTH(N'dbo.Kullanicilar', N'BostaKilitDakika') IS NULL
    ALTER TABLE dbo.Kullanicilar ADD BostaKilitDakika INT NOT NULL CONSTRAINT DF_Kullanicilar_BostaKilit DEFAULT (30)
        CONSTRAINT CK_Kullanicilar_BostaKilit CHECK (BostaKilitDakika BETWEEN 0 AND 240);
GO

/* ---------- 3) Hasarlar: yapay zeka ön analizinin ayrıntısı ---------- */
IF COL_LENGTH(N'dbo.Hasarlar', N'YzOzet') IS NULL
    ALTER TABLE dbo.Hasarlar ADD YzOzet NVARCHAR(500) NULL, YzUyari NVARCHAR(300) NULL, YzTarih DATETIME NULL, YzKaynak NVARCHAR(30) NULL;
GO

/* ---------- 4) İşlem kayıtları sayfası için indeks ---------- */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Loglar_Tarih')
    CREATE INDEX IX_Loglar_Tarih ON dbo.Loglar(Tarih DESC, LogId DESC) INCLUDE (KullaniciId, Islem);
GO

PRINT N'Güncelleme 04 tamamlandı: ' + DB_NAME();
GO
SET NOEXEC OFF;
GO
