using System;
using TMPro;
using TransitEmpire.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace TransitEmpire.Game
{
    /// <summary>The reveal card for a newly discovered city: name, character, size and its new line.</summary>
    public sealed class DiscoveryPopup : ModalCard
    {
        public static DiscoveryPopup Show(DiscoveryResult result, Action visit)
        {
            Haptics.Pulse();
            GameSimulation sim = Game.Sim;
            Station s = sim.Network.Stations[result.StationId];
            ThemeDefinition theme = sim.Data.Themes[s.ThemeIndex];
            Color themeColor = Conversions.Hex(theme.color);

            CityFind find = sim.Finds.Of(s);
            bool special = find.Rarity != FindRarity.Common;
            Color findColor = MomentumHud.RarityColor(find.Rarity);
            DiscoveryPopup d = Create<DiscoveryPopup>("Discovery", new Vector2(980f, special ? 800f : 720f), false);

            Image halo = UiFactory.Image("Halo", d.Body, Game.Sprites.Glow, (special ? findColor : themeColor).WithAlpha(special ? 0.5f : 0.35f));
            halo.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(300f, 300f));
            Image medallion = UiFactory.Image("Medallion", d.Body, Game.Sprites.StationMarker(theme.icon ?? theme.id, theme.color), Color.white);
            medallion.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(150f, 150f));
            Tweens.To(0f, 1f, 0.9f, t =>
            {
                if (medallion == null) return;
                float k = Tweens.Evaluate(Ease.OutBack, t);
                medallion.rectTransform.localScale = new Vector3(k, k, 1f);
                halo.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.4f, 1f, t);
            }, Ease.Linear, null, 0.1f);

            string kicker = result.NewRegion ? "NEW COUNTRY  ·  " + sim.World.RegionOfContinent(s.ContinentId).Name.ToUpperInvariant()
                : result.NewContinent ? "NEW CONTINENT REACHED  ·  " + sim.World.Continents[s.ContinentId].Name.ToUpperInvariant() : "NEW CITY DISCOVERED";
            d.AddText(kicker, 22f, FontWeight.SemiBold, UiTheme.Accent, -200f, 30f).characterSpacing = 12f;
            TextMeshProUGUI name = d.AddText(s.Name, 76f, FontWeight.Bold, UiTheme.Text, -232f, 92f);
            name.textWrappingMode = TextWrappingModes.NoWrap;
            TextScale.AutoSize(name, 40f, 76f);
            d.AddText($"{theme.cityLabel ?? theme.name}  ·  {NumberFormat.Compact(s.Population)} inhabitants", 26f, FontWeight.Medium, themeColor, -326f, 36f);
            d.AddText(s.Description, 24f, FontWeight.Regular, UiTheme.TextSecondary, -374f, 110f, TextAlignmentOptions.Top, true).fontStyle = FontStyles.Italic;

            if (result.ConnectedToStationId >= 0 && result.RouteId >= 0)
            {
                Station other = sim.Network.Stations[result.ConnectedToStationId];
                Route route = sim.Network.Routes[result.RouteId];
                string line = route.Overseas
                    ? $"Ferry line to {other.Name}  ·  {NumberFormat.Distance(route.Length)}"
                    : $"New line to {other.Name}  ·  {NumberFormat.Distance(route.Length)}";
                d.AddText(line, 24f, FontWeight.Medium, UiTheme.Moonlight, -492f, 34f);
            }
            if (theme.bonuses.Count > 0)
                d.AddText(string.Join("   ◆   ", theme.bonuses), 21f, FontWeight.Medium, themeColor.WithAlpha(0.9f), -534f, 32f);

            if (special)
            {
                // A find: what is special here, in the rarity's colour, with a little fanfare.
                Image band = UiFactory.Image("Find", d.Body, Game.Sprites.Pill, findColor.WithAlpha(0.14f));
                band.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -578f), new Vector2(860f, 74f));
                TextMeshProUGUI ft = UiFactory.Text("FindText", band.rectTransform,
                    $"<b>{CityFinds.RarityName(find.Rarity).ToUpperInvariant()} FIND · {find.Name.ToUpperInvariant()}</b>   fares here ×{find.Fare:0.##}\n<size=80%><color=#A7B4BE>{find.Description}</color></size>",
                    22f, FontWeight.Medium, findColor, TextAlignmentOptions.Center);
                ft.rectTransform.Stretch(20f, 20f, 4f, 4f);
                Tweens.To(0f, 1f, 0.6f, t => { if (band != null) band.rectTransform.localScale = new Vector3(Mathf.Lerp(0.6f, 1f, Tweens.Evaluate(Ease.OutBack, t)), 1f, 1f); }, Ease.Linear, null, 0.5f);
                if (find.Rarity >= FindRarity.Rare)
                {
                    Game.Audio?.Play("vip", 0.9f);
                    if (find.Rarity == FindRarity.Legendary) Game.Ui.Celebrate();
                }
            }

            d.AddButton("Continue", null, ButtonStyle.Secondary, d.Close, -200f, 360f);
            d.AddButton("Visit station", "station", ButtonStyle.Primary, () => { d.Close(); visit?.Invoke(); }, 200f, 360f);
            return d;
        }
    }
}
