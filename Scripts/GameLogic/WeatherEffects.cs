using Weather = GameManager.Weather;

internal static class WeatherEffects
{
    public static int ZombieStatBonusPercent(Weather weather) => weather switch
    {
        Weather.Rain => 10,
        Weather.Thunderstorm => 20,
        _ => 0
    };

    public static float SearchNoiseMultiplier(Weather weather, CardKind kind) => (weather, kind) switch
    {
        (Weather.Rain or Weather.Thunderstorm, CardKind.Careful) => 0.5f,
        (Weather.Thunderstorm, CardKind.Quick) => 0f,
        _ => 1f
    };
}
