using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EbePowietrze.Models;
using EbePowietrze.Services;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Text.Json;

namespace EbePowietrze.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly PowietrzeSerwis _serwis;
    private const string CacheKlucz = "ostatnie_dane_powietrze";
    private const string CacheDataKlucz = "ostatnia_data_pobrania";

    public MainViewModel(PowietrzeSerwis serwis)
    {
        _serwis = serwis;
        WczytajZCache();
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OdswiezCommand))]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    private double? _pm10;

    [ObservableProperty]
    private double? _pm25;

    [ObservableProperty]
    private int? _europeanAqi;

    [ObservableProperty]
    private double? _uvIndex;

    [ObservableProperty]
    private string _komunikatBledu = string.Empty;

    [ObservableProperty]
    private bool _czyJestBlad;

    [ObservableProperty]
    private string _statusAktualnosci = "Brak danych";

    [ObservableProperty]
    private Color _kolorPm10 = Colors.Gray;

    [ObservableProperty]
    private string _ocenaPm10 = "Brak odczytu";

    [ObservableProperty]
    private string _poradaDlaMieszkanca = "Odśwież dane, aby zobaczyć zalecenia.";

    [ObservableProperty]
    private string _poradaUv = "Brak danych o UV.";

    private bool MoznaPobrac() => !IsBusy;

    [RelayCommand(CanExecute = nameof(MoznaPobrac))]
    public async Task OdswiezAsync()
    {
        if (IsBusy) return;

        CzyJestBlad = false;
        KomunikatBledu = string.Empty;

        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            CzyJestBlad = true;
            KomunikatBledu = "Brak internetu. Wyświetlam ostatnie zapisane dane (jeśli są dostępne).";
            WczytajZCache();
            IsRefreshing = false;
            return;
        }

        IsBusy = true;
        try
        {
            var odpowiedz = await _serwis.PobierzAsync();
            if (odpowiedz?.Teraz is not null)
            {
                ZastosujDane(odpowiedz.Teraz, $"Dane aktualne (pobrano: {DateTime.Now:HH:mm:ss})");
                ZapiszDoCache(odpowiedz.Teraz);
            }
            else
            {
                CzyJestBlad = true;
                KomunikatBledu = "Serwer zwrócił pustą odpowiedź.";
            }
        }
        catch (HttpRequestException)
        {
            CzyJestBlad = true;
            KomunikatBledu = "Błąd połączenia z serwerem API (spróbuj ponownie za chwilę).";
            WczytajZCache();
        }
        catch (TaskCanceledException)
        {
            CzyJestBlad = true;
            KomunikatBledu = "Przekroczono czas oczekiwania na odpowiedź (Timeout 10s).";
            WczytajZCache();
        }
        catch (Exception ex)
        {
            CzyJestBlad = true;
            KomunikatBledu = $"Nieoczekiwany błąd: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    private async Task PociagnijOdswiezAsync()
    {
        await OdswiezAsync();
    }

    private void ZastosujDane(PowietrzeTeraz dane, string status)
    {
        Pm10 = dane.Pm10;
        Pm25 = dane.Pm25;
        EuropeanAqi = dane.EuropeanAqi;
        UvIndex = dane.UvIndex;
        StatusAktualnosci = status;

        PrzeliczProgiIPorady();
    }

    private void PrzeliczProgiIPorady()
    {
        if (Pm10 is null)
        {
            KolorPm10 = Colors.Gray;
            OcenaPm10 = "Brak danych";
            return;
        }

        if (Pm10 <= 50)
        {
            KolorPm10 = Colors.Green;
            OcenaPm10 = "Dobra jakość powietrza (w normie ≤ 50 µg/m³)";
            PoradaDlaMieszkanca = "Powietrze jest czyste. Możesz swobodnie spacerować, uprawiać sport na zewnątrz i wietrzyć mieszkanie.";
        }
        else if (Pm10 <= 100)
        {
            KolorPm10 = Colors.Orange;
            OcenaPm10 = "Umiarkowana / Przekroczona norma (> 50 µg/m³)";
            PoradaDlaMieszkanca = "Przekroczona norma dobowa PM10. Osoby wrażliwe (dzieci, seniorzy, astmatycy) powinny ograniczyć długi wysiłek na zewnątrz.";
        }
        else
        {
            KolorPm10 = Colors.Red;
            OcenaPm10 = "Zła jakość powietrza (> 100 µg/m³)";
            PoradaDlaMieszkanca = "Wysokie stężenie pyłów! Zostań w domu, zamknij okna i nie wietrz mieszkania. Jeśli musisz wyjść, załóż maskę antysmogową.";
        }

        if (UvIndex is null || UvIndex < 3)
            PoradaUv = "Niski indeks UV (< 3): ochrona przeciwsłoneczna nie jest konieczna.";
        else if (UvIndex < 6)
            PoradaUv = "Umiarkowany indeks UV (3–5): załóż okulary przeciwsłoneczne i użyj kremu z filtrem SPF 30.";
        else
            PoradaUv = "Wysoki indeks UV (≥ 6): unikaj słońca w południe, stosuj krem SPF 50 i nakrycie głowy.";
    }

    private void ZapiszDoCache(PowietrzeTeraz dane)
    {
        var json = JsonSerializer.Serialize(dane);
        Preferences.Default.Set(CacheKlucz, json);
        Preferences.Default.Set(CacheDataKlucz, DateTime.Now.ToString("dd.MM.yyyy HH:mm"));
    }

    private void WczytajZCache()
    {
        var json = Preferences.Default.Get(CacheKlucz, string.Empty);
        if (string.IsNullOrEmpty(json)) return;

        var dane = JsonSerializer.Deserialize<PowietrzeTeraz>(json);
        var dataZapisu = Preferences.Default.Get(CacheDataKlucz, "nieznana data");
        if (dane is not null)
        {
            ZastosujDane(dane, $"Tryb offline — ostatni zapis z: {dataZapisu}");
        }
    }
}