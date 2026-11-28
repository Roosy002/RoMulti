# RoMulti

Roblox için **multi-instance + çoklu hesap yöneticisi** (Windows). Birden fazla Roblox penceresini aynı anda açar, hesaplarını kaydeder ve seçtiğin hesapları tek tıkla aynı oyuna (Place ID) sokar.

> Roblox ile bağlantılı değildir. Kendi sorumluluğunuzda kullanın. Roblox bir güncellemeyle multi-instance'ı engelleyebilir.

| Hesaplar | Ayarlar |
|---|---|
| ![Hesaplar](docs/screenshot-0.png) | ![Ayarlar](docs/screenshot-2.png) |

## Özellikler

- **Multi-instance**: `ROBLOX_singletonEvent` / `ROBLOX_singletonMutex` kilidini Roblox'tan önce tutar
- **⚡ Çift Instance Aç**: Roblox zaten açıkken bile multi-instance'ı açar — açık Roblox'taki kilit handle'ını kapatır, oyun açık kalır (handle.exe gerekmez). İstersen Ayarlar'dan otomatik yapılabilir.
- **Hesap yönetimi**
  - Gömülü tarayıcıda Roblox'un kendi giriş sayfasıyla ekleme (şifreni sen yazarsın, uygulama görmez)
  - veya `.ROBLOSECURITY` cookie yapıştırarak ekleme
  - Cookie'ler **Windows DPAPI** ile şifrelenir; sadece senin Windows kullanıcın çözebilir
  - Doğrula, not ekle, sil
- **Oyuna giriş**: hesapları işaretle → Place ID (opsiyonel sunucu JobId) gir → **▶ Oyuna Gir (F1)**
  - Hesaplar arası bekleme süresi ayarlanabilir
  - Açılan pencere otomatik olarak hesap adıyla etiketlenir (`Roblox - hesapadi`)
- **Açık Pencereler**: öne getir, küçült, etiketle, öncelik, RAM temizle, kapat, pencereleri ızgaraya diz
- Natro Macro tarzı arayüz, 7 renk teması (MacLion3, Allure, BlueGray, Concaved, Default, Ember, Midnight), Always On Top
- Kısayollar: **F1** = seçili hesaplarla oyuna gir, **F3** = tüm Roblox'ları kapat
- Sistem tepsisi menüsü

## İndirme

[Releases](../../releases) sayfasından:

| Dosya | Açıklama |
|---|---|
| `RoMulti.exe` | Tek dosya, kurulum gerektirmez (~50 MB) |
| `RoMulti-small.exe` | Küçük sürüm, [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) gerekir |

Gereksinim: Windows 10/11 x64, Microsoft Edge WebView2 Runtime (Windows'ta genelde yüklü).

## Kullanım

1. Tüm Roblox pencerelerini kapat, **RoMulti**'yi aç → başlıkta yeşil **MULTI: AKTİF** yazmalı.
2. **Hesaplar** sekmesi → **+ Giriş Yaparak Ekle** ile her hesabı ekle.
3. Girmek istediğin hesapları işaretle.
4. Place ID'yi yaz (oyun linkindeki sayı: `roblox.com/games/`**`123456789`**/...).
   Aynı sunucuya girmek için JobId de yazabilirsin.
5. **▶ Oyuna Gir (F1)**.

İpucu: Gömülü tarayıcıyla eklediğin hesaptan o tarayıcıda **çıkış yapma** — çıkış yapmak kaydedilen oturumu geçersiz kılar. Uygulama giriş profilini zaten kendisi siler.

## Güvenlik

- `.ROBLOSECURITY` cookie'si hesabına tam erişim verir. **Kimseyle paylaşma.**
- Hesaplar `%AppData%\RoMulti\accounts.json` içinde DPAPI ile şifreli tutulur.
- Uygulama cookie'yi sadece `roblox.com` API'lerine gönderir (`users.roblox.com`, `auth.roblox.com`).

## Nasıl çalışır

| Parça | Yöntem | Esinlenilen |
|---|---|---|
| Multi-instance | Kilit adını önceden tutmak | [MultiBloxy](https://github.com/Zgoly/MultiBloxy), [Fliktem](https://github.com/Fliktem/Multiple-Roblox-Instances) |
| Düzelt | `NtQuerySystemInformation` + `DuplicateHandle(DUPLICATE_CLOSE_SOURCE)` | [Clayell](https://github.com/Clayell/Roblox-Multi-Instance-Script) (handle.exe) |
| Hesapla giriş | `auth.roblox.com/v1/authentication-ticket` → `roblox-player:` protokolü | Roblox Account Manager |

## Derleme

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o out
```

## Lisans

MIT
