using System.Globalization;
using System.Windows.Media;

namespace QCEditor.Core;

public sealed record UpgradeDef(string Key, string NameEn, string NameDe, string DescEn, string DescDe, int Max, (double Cost, double Value)[] Levels)
{
    private (string Name, string Desc, string Icon) Game => GameData.UpgradeText.TryGetValue(Key, out var g) ? g : (null, null, null);
    /// <summary>Name as shown in the game (its own localization), else our fallback.</summary>
    public string Name => Game.Name != null && GameText.Has(Game.Name) ? GameText.T(Game.Name) : Loc.T(NameDe, NameEn);
    public string Desc => Game.Desc != null && GameText.Has(Game.Desc) ? GameText.T(Game.Desc) : Loc.T(DescDe, DescEn);
    /// <summary>Upgrade icon sprite from the game ("#Name").</summary>
    public string Icon => Game.Icon != null ? "#" + Game.Icon : null;
    public bool IsUltimate => Key.EndsWith("Ultimate");
}

public sealed record UpgradeGroup(string Key, string NameDe, string NameEn, string Glyph, Color Accent, int? Tool, List<UpgradeDef> Upgrades, string NameKey = null)
{
    public string Name => NameKey != null && GameText.Has(NameKey) ? GameText.T(NameKey) : Loc.T(NameDe, NameEn);
}

public sealed record ToolDef(int Id, string NameDe, string NameEn, string Glyph, Color Accent, string DescDe, string DescEn, string NameKey = null)
{
    public string Name => NameKey != null && GameText.Has(NameKey) ? GameText.T(NameKey) : Loc.T(NameDe, NameEn);
    public string Desc => Loc.T(DescDe, DescEn);
}

/// <summary>Static game knowledge, extracted from the game's IL2CPP metadata and sharedassets0.assets (game version from Dec 2026).</summary>
public static class GameData
{
    public static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    // ToolType enum (value order verified in global-metadata.dat)
    public static readonly ToolDef[] Tools =
    {
        new(0, "Hände", "Hands", "#Hand", C("#FFB86B"), "Karotten mit bloßen Händen ausreißen.", "Pull carrots with your bare hands.", "hands.name"),
        new(1, "Mistgabel", "Pitchfork", "#Pitchfork", C("#FF8A3D"), "Gräbt ganze Streifen Erde auf.", "Digs up whole strips of ground.", "fork.name"),
        new(2, "Karottensauger", "Carrot Vacuum", "#Vacuum", C("#5CC8FF"), "Saugt lose Karotten ein.", "Sucks up loose carrots.", "vacuum.name"),
        new(3, "Granatwerfer", "Grenade Launcher", "#GrenadeLauncher", C("#FF5A6E"), "Sprengt Karotten aus dem Boden.", "Blasts carrots out of the ground.", "grenade.name"),
        new(4, "Luftangriff", "Air Strike", "#AirStrike", C("#C38CFF"), "Ruft einen Bombenteppich.", "Calls in a carpet bombing run.", "air-strike.name"),
        new(5, "Drohnenschwarm", "Drone Swarm", "@drone", C("#7EE0C0"), "Im Spiel vorhanden, evtl. noch nicht fertig.", "Exists in the game files, may be unfinished.", "drone-swarm.name"),
        new(6, "Rechen", "Rake", "#Rake", C("#7BE07B"), "Recht Karotten zusammen.", "Rakes carrots together.", "rake.name"),
        new(7, "Bumerang", "Boomerang", "#Boomerang", C("#FFD84D"), "Fliegt und gräbt auf seinem Weg.", "Flies out and digs along its path.", "boomerang.name"),
        new(8, "Signalbake", "Beacon", "#Beacon", C("#4DD6FF"), "Ruft deine Roboter herbei.", "Summons your robots.", "beacon.name"),
    };

    public static ToolDef Tool(int id) => Tools.FirstOrDefault(t => t.Id == id) ?? new ToolDef(id, $"Werkzeug {id}", $"Tool {id}", "", Colors.Gray, "", "");

    // RobotType enum
    public static readonly (int Id, string De, string En, string Glyph, Color Accent)[] Robots =
    {
        (0, "Transporter", "Hauler", "#Robot_Hauler", C("#FFB86B")),
        (1, "Pflücker", "Plucker", "#Robot_Plucker", C("#7BE07B")),
        (2, "Sammler", "Collector", "#Robot_Collector", C("#5CC8FF")),
    };
    private static readonly string[] RobotKeys = { "robot.name", "plucker.name", "collector.name" };
    public static string RobotName(int t) => t >= 0 && t < RobotKeys.Length && GameText.Has(RobotKeys[t]) ? GameText.T(RobotKeys[t])
        : Robots.Where(r => r.Id == t).Select(r => Loc.T(r.De, r.En)).FirstOrDefault() ?? "?";
    public static Color RobotColor(int t) => Robots.Where(r => r.Id == t).Select(r => r.Accent).FirstOrDefault();

    public static readonly (int Id, string De, string En)[] MandragoraStates =
    {
        (0, "Schläft", "Sleeping"), (1, "Schreit", "Screaming"), (2, "Rennt", "Running"), (3, "Flieht", "Escaping"), (4, "Tot", "Dead"),
    };

    public static readonly (int Id, string De, string En)[] TutorialSteps =
    {
        (0, "Karotten sammeln", "Collect carrots"), (1, "Karotten verkaufen", "Sell carrots"), (2, "Hände aufwerten", "Upgrade hands"),
        (3, "Feld abschließen", "Complete field"), (4, "Schlüssel aufheben", "Pick up key"), (5, "Tor öffnen", "Unlock gate"),
        (6, "Scheune besuchen", "Visit barn"), (7, "Scheunenschlüssel", "Pick up barn key"), (8, "Weiteres Tor öffnen", "Unlock another gate"),
        (9, "Abgeschlossen", "Complete"),
    };

    // ------------------------------------------------------------------ upgrades
    // Format per line: key | EN name | DE name | max level | levels "cost:value ..." | EN description | DE description
    private const string UpgradeTable = @"
HandsUpgrades/HoldToHarvestUpgrade|Hold to Pull|Gedrückt halten|1|0:0 1:1|Hold the action button to keep pulling carrots|Aktionstaste halten, um weiter Karotten zu ziehen
HandsUpgrades/DamageUpgrade|Pull Power|Zugkraft|7|0:20 2:35 6:50 18:60 50:65 105:71.1 200:80 360:95|Pull carrots free with fewer tugs|Karotten mit weniger Zügen herausziehen
HandsUpgrades/HarvestRateUpgrade|Pull Speed|Zieh-Tempo|7|0:2 2:2.13 5:2.31 15:2.38 40:2.45 95:2.55 165:2.75 310:3|Pull at carrots more often|Öfter an Karotten ziehen
HandsUpgrades/MaxDamageCountUpgrade|Harvest Count|Ernte-Anzahl|3|0:3 15:4 140:5 565:6|Increase the number of carrots you can pull and pick up at once|Mehr Karotten gleichzeitig ziehen und aufheben
HandsUpgrades/LuckUpgrade|Luck|Glück|4|0:0.25 35:5 120:10 320:25 685:50|Find bonus coins when pulling carrots by hand|Bonus-Münzen beim Ziehen mit der Hand finden
HandsUpgrades/HandsUltimate|Explosive Strikes|Explosive Schläge|1||Strike the ground with your hands to dig up a carrot|Mit den Händen auf den Boden schlagen, um Karotten freizulegen
PlayerUpgrades/InventoryUpgrade|Inventory|Inventar|8|0:5 3:15 10:50 25:100 75:250 250:500 750:750 1250:1000 2000:1000|Carry more carrots|Mehr Karotten tragen
PlayerUpgrades/SprintUpgrade|Sprint|Sprint|4|15:7 100:8 300:9 500:10|Hold sprint to sprint. Each level lets you run faster|Sprinttaste halten. Jede Stufe macht dich schneller
PlayerUpgrades/CarrotVisionUpgrade|Carrot Vision|Karotten-Blick|5|100:10 120:15 155:20 215:25 350:30|Highlight carrots in your current field. Each level increases the duration|Hebt Karotten im aktuellen Feld hervor. Jede Stufe verlängert die Dauer
PlayerUpgrades/JumpUpgrade|Jump|Sprung|5||Press jump in midair to jump again|In der Luft erneut springen (Doppelsprung)
SellPointUpgrades/UnlockRadiusUpgrade|Unlock Radius|Freischalt-Radius|7|0:3 105:3.4 295:3.75 745:4.1 1150:4.4 1675:4.8 2250:5.25 3100:6|Increase the radius from which a sell point pulls in carrots when you unlock it|Größerer Radius, aus dem eine Verkaufsstelle beim Freischalten Karotten einsammelt
SellPointUpgrades/CarrotPriceUpgrade|Carrot Price|Karottenpreis|4|0:0.25 1500:0.3 10500:0.35 18000:0.4 30000:0.45|Increase the sell price of every carrot|Erhöht den Verkaufspreis jeder Karotte
FountainUpgrades/FountainBuffDurationUpgrade|Fountain Buff Duration|Brunnen-Buffdauer|4|0:0.5 130:1 360:1.5 655:2 1100:2.5|Make fountain buffs last longer|Brunnen-Buffs halten länger
FountainUpgrades/FountainCooldownUpgrade|Fountain Cooldown|Brunnen-Abklingzeit|4|0:2.5 130:2 360:1.5 655:1 1100:0.5|Reduce the time fountains take to refill|Brunnen füllen sich schneller wieder
ForkUpgrades/ReachUpgrade|Toss|Wurfweite|5||Toss carrots farther|Karotten weiter werfen
ForkUpgrades/DamageUpgrade|Digging Power|Grabkraft|8|0:60 45:75 85:85 140:92.5 210:100 300:110 450:125 735:145 1400:180|Dig up carrots with fewer strikes|Karotten mit weniger Stichen ausgraben
ForkUpgrades/HarvestRateUpgrade|Digging Speed|Grab-Tempo|8|0:1.6 25:1.8 50:1.95 80:2.1 125:2.2 180:2.3 270:2.48 450:2.7 875:3|Dig more often|Öfter graben
ForkUpgrades/WidthUpgrade|Digging Width|Grabbreite|8|0:1.25 50:1.4 90:1.53 130:1.65 175:1.78 220:1.91 285:2.07 420:2.25 750:2.5|Dig a wider patch of ground per strike|Breiteren Streifen pro Stich graben
ForkUpgrades/LengthUpgrade|Digging Length|Grablänge|8|0:1.5 40:2.01 80:2.38 125:2.61 170:2.74 225:2.88 310:3.15 490:3.73 960:5|Dig a longer patch of ground per strike|Längeren Streifen pro Stich graben
ForkUpgrades/ForkUltimate|Harvest Wave|Erntewelle|1||Digging with the Pitchfork releases an energy wave that digs up carrots in its path|Die Mistgabel entfesselt eine Energiewelle, die Karotten auf ihrem Weg ausgräbt
RakeUpgrades/HarvestRateUpgrade|Harvest Speed|Ernte-Tempo|8|0:1.6 25:1.8 65:1.95 115:2.1 160:2.2 210:2.3 270:2.48 475:2.7 700:3|Rake up carrots more often|Öfter Karotten zusammenrechen
RakeUpgrades/WidthUpgrade|Raking Area Width|Rechbreite|5|0:1.3 40:1.64 110:1.98 215:2.32 465:2.66 1150:3|Rake a wider area|Breiteren Bereich rechen
RakeUpgrades/LengthUpgrade|Raking Area Length|Rechlänge|5|0:3 50:3.4 120:3.8 250:4.2 525:4.6 1225:5|Rake a longer strip of ground|Längeren Streifen rechen
RakeUpgrades/DragPowerUpgrade|Raking Power|Rechkraft|8|0:5 40:5.25 75:5.75 135:6 185:6.5 240:7 375:7.5 565:8 875:8.5|Raking carrots will be easier|Karotten lassen sich leichter rechen
RakeUpgrades/MaxInteractionCountUpgrade|Amount Raked|Rechmenge|5|0:20 50:30 125:40 280:50 625:60 1575:70|Increases the number of carrots raked|Mehr Karotten pro Rechenzug
RakeUpgrades/RakeUltimate|Carrot Stream|Karottenstrom|1||While you stand still, swinging the Rake creates an air current that draws in carrots|Im Stand erzeugt der Rechen einen Luftstrom, der Karotten anzieht
GrenadeUpgrades/RadiusUpgrade|Blast Radius|Explosionsradius|4|0:3 125:3.5 675:4 1550:4.5 2925:5|Blast a larger area with each grenade|Jede Granate sprengt eine größere Fläche
GrenadeUpgrades/SpeedUpgrade|Firing Speed|Feuerrate|3|0:0.6 300:0.87 2250:1.13 4300:1.4|Fire grenades more often|Öfter Granaten abfeuern
GrenadeUpgrades/AccuracyUpgrade|Accuracy|Präzision|5|0:1 125:0.75 375:0.5 860:0.3 1950:0.15 2650:0|Reduce grenade spread for more accurate shots|Weniger Streuung für präzisere Schüsse
GrenadeUpgrades/LaunchSpeedUpgrade|Firing Range|Reichweite|5|0:13 125:15.75 375:17.5 860:18.65 2250:20.5 3975:25|Fire grenades farther|Granaten weiter schießen
GrenadeUpgrades/GrenadeLauncherUltimate|Cluster Bombs|Splitterbomben|1||When a grenade explodes, it releases three smaller grenades|Explodierende Granaten setzen drei kleinere Granaten frei
VacuumUpgrades/MaxPickupCountUpgrade|Suction Capacity|Saugkapazität|8|0:2 135:4 320:6 530:8 775:10 1050:12 1400:14 1850:16 2400:20|Suck up more loose carrots at once|Mehr lose Karotten auf einmal einsaugen
VacuumUpgrades/RadiusUpgrade|Suction Radius|Saugradius|8|0:2 175:2.3 360:2.52 585:2.69 840:2.83 1100:2.97 1650:3.17 2650:3.49 3785:4|Suck up carrots across a wider area|Karotten aus größerem Bereich einsaugen
VacuumUpgrades/ReachUpgrade|Suction Reach|Saugreichweite|8|0:2 120:3 265:4 470:5 700:6 960:7 1180:8 1550:9 1850:10|Suck up carrots from farther away|Karotten aus größerer Entfernung einsaugen
VacuumUpgrades/VacuumUltimate|Turbo Motor|Turbomotor|1||The Carrot Vacuum can now suck carrots straight out of the ground|Der Sauger zieht Karotten direkt aus dem Boden
BoomerangUpgrades/DamageRadiusUpgrade|Impact Radius|Aufprallradius|8|0:0.5 100:0.57 200:0.62 350:0.67 450:0.71 600:0.75 800:0.8 1050:0.88 1450:1|The impact radius beneath the boomerang increases|Größerer Wirkradius unter dem Bumerang
BoomerangUpgrades/ThrowRateUpgrade|Throw Rate|Wurfrate|8|0:0.7 150:0.78 250:0.83 400:0.88 550:0.92 700:0.96 800:1.01 900:1.08 1050:1.2|Throw the boomerang more often|Den Bumerang öfter werfen
BoomerangUpgrades/ThrowDistanceUpgrade|Throw Distance|Wurfweite|8|0:8 150:10.29 250:12.29 350:13.97 400:15.49 500:17.18 600:19.52 700:23.32 850:30|Fly farther before returning|Fliegt weiter, bevor er zurückkehrt
BoomerangUpgrades/FlySpeedUpgrade|Fly Speed|Fluggeschwindigkeit|8|0:10 150:11.35 250:12.45 350:13.34 450:14.14 550:14.99 650:16.07 850:17.62 1150:20|Increase the boomerang's flight speed|Höhere Fluggeschwindigkeit
BoomerangUpgrades/BoomerangUltimate|Boomerang Barrage|Bumerang-Hagel|1||Up to three boomerangs can be in flight at the same time|Bis zu drei Bumerangs gleichzeitig in der Luft
AirStrikeUpgrades/CooldownUpgrade|Faster Air Strikes|Schnellere Luftschläge|6|0:60 220:55 375:50 560:45 785:40 1200:35 1820:30|Call in air strikes more often|Öfter Luftschläge anfordern
AirStrikeUpgrades/AreaLengthUpgrade|Bomb Count|Bombenanzahl|2|0:4 1375:5 2350:6|Drop more bombs along the flight path|Mehr Bomben entlang der Flugbahn
AirStrikeUpgrades/BombDensityUpgrade|Strike Width|Angriffsbreite|2|0:1 850:2 1325:3|Add bomb lanes to widen the air strike|Zusätzliche Bombenreihen
AirStrikeUpgrades/ExplosionRadiusUpgrade|Blast Radius|Explosionsradius|6|0:4 315:4.2 420:4.35 650:4.5 970:4.6 1480:4.75 1675:5|Each bomb blasts a larger area|Jede Bombe sprengt eine größere Fläche
AirStrikeUpgrades/AirStrikeUltimate|Cleanup Crew|Aufräumtrupp|1||Drones launched from the plane collect all carrots dug up by the explosions|Drohnen sammeln alle freigesprengten Karotten ein
BeaconUpgrades/BeaconCountUpgrade|Number of Robots|Anzahl Roboter|8|0:2 95:3 175:4 285:5 405:6 525:8 645:10 785:12 945:14|The beacon can summon more active robots to its location|Die Bake ruft mehr aktive Roboter herbei
BeaconUpgrades/BeaconArrivalSpeedUpgrade|Arrival Speed|Ankunftstempo|6|0:6 145:6.5 245:7.25 365:8 495:8.75 655:9.5 915:11|Increases robot travel speed to the beacon|Roboter erreichen die Bake schneller
BeaconUpgrades/BeaconWorkSpeedUpgrade|Work Speed|Arbeitstempo|5|0:0 435:0.5 715:1 1085:1.5 1565:2 2200:2.5|Robots near the beacon work faster and more efficiently|Roboter an der Bake arbeiten schneller
BeaconUpgrades/BeaconUltimate|Instant Call|Sofortruf|1||All active robots teleport to the Beacon|Alle aktiven Roboter teleportieren zur Bake
CollectorUpgrades/MovementSpeedUpgrade|Move Speed|Lauftempo|3|0:1.5 125:2.25 315:3 625:4|Collectors move faster while gathering carrots|Sammler bewegen sich schneller
CollectorUpgrades/CapacityUpgrade|Capacity|Kapazität|8|0:200 90:300 165:400 245:500 340:600 450:700 580:800 750:900 975:1000|Collectors store more carrots inside them|Sammler fassen mehr Karotten
CollectorUpgrades/CollectSpeedUpgrade|Collect Speed|Sammeltempo|8|0:5 115:6 200:6 310:7 440:8 570:9 715:10 860:11 1000:12|Collectors pick up more carrots at once and collect more often|Sammler nehmen mehr Karotten auf einmal und öfter auf
PluckerUpgrades/MovementSpeedUpgrade|Move Speed|Lauftempo|3|0:1.5 125:2.25 315:3 625:4|Pluckers move faster between carrots|Pflücker laufen schneller zwischen Karotten
PluckerUpgrades/PickupRateUpgrade|Pull Speed|Zieh-Tempo|8|0:2 200:2.5 330:3 510:3.5 740:4 1000:4.5 1340:5 1600:5.5 1850:6|Pluckers tug at carrots more often|Pflücker ziehen öfter an Karotten
PluckerUpgrades/PickupCountUpgrade|Amount Pulled|Zieh-Menge|4|0:3 330:4 740:5 1340:6 1850:7|Increases the number of carrots pulled from the ground at once|Mehr Karotten auf einmal aus dem Boden
PluckerUpgrades/PullPowerUpgrade|Pull Power|Zugkraft|4|0:145 200:155 525:165 860:175 1200:185|Pluckers pull carrots out of the ground more easily|Pflücker ziehen Karotten leichter heraus
HaulerUpgrades/MovementSpeedUpgrade|Move Speed|Lauftempo|4|0:1.5 125:2 315:3 625:4.25 1050:5.5|Haulers move faster between boxes and sell points|Transporter laufen schneller zwischen Kisten und Verkaufsstellen
HaulerUpgrades/BoxSlotsUpgrade|Capacity|Kapazität|2|0:1 625:2 1600:3|Each robot transports more boxes of carrots at once|Jeder Roboter transportiert mehr Kisten gleichzeitig
HaulerUpgrades/LoadingSpeedUpgrade|Loading Speed|Ladetempo|7|0:1 120:1.25 240:1.5 420:2 600:2.5 780:3 900:3.5 1150:4|Haulers load and unload carrot boxes faster|Transporter be- und entladen schneller
";

    private static readonly (string Key, string De, string En, string Glyph, string Color, int? Tool, string NameKey)[] GroupMeta =
    {
        ("HandsUpgrades", "Hände", "Hands", "#Hand", "#FFB86B", 0, "hands.name"),
        ("PlayerUpgrades", "Spieler", "Player", "#Player", "#FF7FB0", null, "player.name"),
        ("SellPointUpgrades", "Verkaufsstelle", "Sell Point", "#SellPoints", "#FFD84D", null, "sell-point.name"),
        ("FountainUpgrades", "Brunnen", "Fountain", "#Fountain", "#5CC8FF", null, "fountain.name"),
        ("ForkUpgrades", "Mistgabel", "Pitchfork", "#Pitchfork", "#FF8A3D", 1, "fork.name"),
        ("RakeUpgrades", "Rechen", "Rake", "#Rake", "#7BE07B", 6, "rake.name"),
        ("GrenadeUpgrades", "Granatwerfer", "Grenade Launcher", "#GrenadeLauncher", "#FF5A6E", 3, "grenade.name"),
        ("VacuumUpgrades", "Karottensauger", "Carrot Vacuum", "#Vacuum", "#5CC8FF", 2, "vacuum.name"),
        ("BoomerangUpgrades", "Bumerang", "Boomerang", "#Boomerang", "#FFD84D", 7, "boomerang.name"),
        ("AirStrikeUpgrades", "Luftangriff", "Air Strike", "#AirStrike", "#C38CFF", 4, "air-strike.name"),
        ("BeaconUpgrades", "Signalbake", "Beacon", "#Beacon", "#4DD6FF", 8, "beacon.name"),
        ("CollectorUpgrades", "Sammler", "Collector", "#Robot_Collector", "#5CC8FF", null, "collector.name"),
        ("PluckerUpgrades", "Pflücker", "Plucker", "#Robot_Plucker", "#7BE07B", null, "plucker.name"),
        ("HaulerUpgrades", "Transporter", "Hauler", "#Robot_Hauler", "#FFB86B", null, "robot.name"),
    };

    /// <summary>Save key → (game name key, game description key, icon sprite). Icons as referenced by the game's upgrade assets.</summary>
    public static readonly Dictionary<string, (string Name, string Desc, string Icon)> UpgradeText = new()
    {
        ["HandsUpgrades/HoldToHarvestUpgrade"] = ("hands.hold-to-harvest.name", "hands.hold-to-harvest.description", "HoldToHarvest"),
        ["HandsUpgrades/DamageUpgrade"] = ("hands.damage.name", "hands.damage.description", "MaxDamage"),
        ["HandsUpgrades/HarvestRateUpgrade"] = ("hands.harvest-rate.name", "hands.harvest-rate.description", "HarvestRate"),
        ["HandsUpgrades/MaxDamageCountUpgrade"] = ("hands.max-damage-count.name", "hands.max-damage-count.description", "MaxInteract"),
        ["HandsUpgrades/LuckUpgrade"] = ("player.luck.name", "player.luck.bonus-coins.description", "Luck"),
        ["HandsUpgrades/HandsUltimate"] = ("hands.ultimate.name", "hands.ultimate.description", "Hand"),
        ["PlayerUpgrades/InventoryUpgrade"] = ("player.inventory.name", "player.inventory.carry-more.description", "Inventory"),
        ["PlayerUpgrades/SprintUpgrade"] = ("player.sprint.name", "player.sprint.description", "Sprint"),
        ["PlayerUpgrades/CarrotVisionUpgrade"] = ("player.carrot-vision.name", "player.carrot-vision.description", "Highlight"),
        ["PlayerUpgrades/JumpUpgrade"] = ("player.jump.name", "player.jump.description", "Jump"),
        ["SellPointUpgrades/UnlockRadiusUpgrade"] = ("sell-point.unlock-radius.name", "sell-point.unlock-radius.description", "Radius"),
        ["SellPointUpgrades/CarrotPriceUpgrade"] = ("sell-point.carrot-price.name", "sell-point.carrot-price.description", "CarrotPrice"),
        ["FountainUpgrades/FountainBuffDurationUpgrade"] = ("fountain.buff-duration.name", "fountain.buff-duration.description", "ShowCooldown"),
        ["FountainUpgrades/FountainCooldownUpgrade"] = ("fountain.cooldown.name", "fountain.cooldown.description", "HarvestRate"),
        ["ForkUpgrades/ReachUpgrade"] = ("fork.reach.name", "fork.reach.description", "Toss_0"),
        ["ForkUpgrades/DamageUpgrade"] = ("fork.damage.name", "fork.damage.description", "MaxDamage"),
        ["ForkUpgrades/HarvestRateUpgrade"] = ("fork.harvest-rate.name", "fork.harvest-rate.description", "HarvestRate"),
        ["ForkUpgrades/WidthUpgrade"] = ("fork.width.name", "fork.width.description", "DiggingWidth"),
        ["ForkUpgrades/LengthUpgrade"] = ("fork.length.name", "fork.length.description", "DiggingLength"),
        ["ForkUpgrades/ForkUltimate"] = ("fork.ultimate.name", "fork.ultimate.description", "Pitchfork"),
        ["RakeUpgrades/HarvestRateUpgrade"] = ("rake.harvest-rate.name", "rake.harvest-rate.description", "HarvestRate"),
        ["RakeUpgrades/WidthUpgrade"] = ("rake.area-width.name", "rake.area-width.description", "DiggingWidth"),
        ["RakeUpgrades/LengthUpgrade"] = ("rake.area-length.name", "rake.area-length.description", "DiggingLength"),
        ["RakeUpgrades/DragPowerUpgrade"] = ("rake.drag-power.name", "rake.drag-power.description", "Drag Power"),
        ["RakeUpgrades/MaxInteractionCountUpgrade"] = ("rake.max-interaction-count.name", "rake.max-interaction-count.description", "Rake Pickup Count"),
        ["RakeUpgrades/RakeUltimate"] = ("rake.ultimate.name", "rake.ultimate.description", "Rake"),
        ["GrenadeUpgrades/RadiusUpgrade"] = ("grenades.radius.name", "grenades.radius.description", "Radius"),
        ["GrenadeUpgrades/SpeedUpgrade"] = ("grenades.speed.name", "grenades.speed.description", "HarvestRate"),
        ["GrenadeUpgrades/AccuracyUpgrade"] = ("grenades.accuracy.name", "grenades.accuracy.description", "MaxInteract"),
        ["GrenadeUpgrades/LaunchSpeedUpgrade"] = ("grenade-launcher.firing-range.name", "grenade-launcher.firing-range.description", "Toss_0"),
        ["GrenadeUpgrades/GrenadeLauncherUltimate"] = ("grenade-launcher.ultimate.name", "grenade-launcher.ultimate.description", "GrenadeLauncher"),
        ["VacuumUpgrades/MaxPickupCountUpgrade"] = ("vacuum.max-pickup-count.name", "vacuum.max-pickup-count.description", "MaxPickup"),
        ["VacuumUpgrades/RadiusUpgrade"] = ("vacuum.radius.name", "vacuum.radius.description", "Radius"),
        ["VacuumUpgrades/ReachUpgrade"] = ("vacuum.reach.name", "vacuum.reach.description", "Reach"),
        ["VacuumUpgrades/VacuumUltimate"] = ("vacuum.ultimate.name", "vacuum.ultimate.description", "Vacuum"),
        ["BoomerangUpgrades/DamageRadiusUpgrade"] = ("boomerang.impact-radius.name", "boomerang.impact-radius.description", "Radius"),
        ["BoomerangUpgrades/ThrowRateUpgrade"] = ("boomerang.throw-rate.name", "boomerang.throw-rate.description", "Throw Rate"),
        ["BoomerangUpgrades/ThrowDistanceUpgrade"] = ("boomerang.throw-distance.name", "boomerang.throw-distance.description", "Throw Distance"),
        ["BoomerangUpgrades/FlySpeedUpgrade"] = ("boomerang.fly-speed.name", "boomerang.fly-speed.description", "Fly Speed"),
        ["BoomerangUpgrades/BoomerangUltimate"] = ("boomerang.ultimate.name", "boomerang.ultimate.description", "Boomerang"),
        ["AirStrikeUpgrades/CooldownUpgrade"] = ("air-strike.cooldown.name", "air-strike.cooldown.description", "HarvestRate"),
        ["AirStrikeUpgrades/AreaLengthUpgrade"] = ("air-strike.area-length.name", "air-strike.area-length.description", "Strike Length"),
        ["AirStrikeUpgrades/BombDensityUpgrade"] = ("air-strike.bomb-density.name", "air-strike.bomb-density.description", "MaxInteract"),
        ["AirStrikeUpgrades/ExplosionRadiusUpgrade"] = ("air-strike.explosion-radius.name", "air-strike.explosion-radius.description", "Radius"),
        ["AirStrikeUpgrades/AirStrikeUltimate"] = ("air-strike.ultimate.name", "air-strike.ultimate.description", "AirStrike"),
        ["BeaconUpgrades/BeaconCountUpgrade"] = ("beacon.robot-count.name", "beacon.robot-count.description", "Number of Robots"),
        ["BeaconUpgrades/BeaconArrivalSpeedUpgrade"] = ("beacon.arrival-speed.name", "beacon.arrival-speed.description", "Arrival Speed"),
        ["BeaconUpgrades/BeaconWorkSpeedUpgrade"] = ("beacon.work-speed.name", "beacon.work-speed.description", "Work Speed"),
        ["BeaconUpgrades/BeaconUltimate"] = ("beacon.ultimate.name", "beacon.ultimate.description", "Beacon"),
        ["CollectorUpgrades/MovementSpeedUpgrade"] = ("collector.movement-speed.name", "collector.movement-speed.description", "Sprint"),
        ["CollectorUpgrades/CapacityUpgrade"] = ("collector.capacity.name", "collector.capacity.description", "Inventory"),
        ["CollectorUpgrades/CollectSpeedUpgrade"] = ("collector.collect-speed.name", "collector.collect-speed.description", "Work Speed"),
        ["PluckerUpgrades/MovementSpeedUpgrade"] = ("plucker.movement-speed.name", "plucker.movement-speed.description", "Sprint"),
        ["PluckerUpgrades/PickupRateUpgrade"] = ("plucker.pickup-rate.name", "plucker.pickup-rate.description", "HarvestRate"),
        ["PluckerUpgrades/PickupCountUpgrade"] = ("plucker.pickup-count.name", "plucker.pickup-count.description", "MaxPickup"),
        ["PluckerUpgrades/PullPowerUpgrade"] = ("plucker.pull-power.name", "plucker.pull-power.description", "MaxDamage"),
        ["HaulerUpgrades/MovementSpeedUpgrade"] = ("robot.movement-speed.name", "robot.movement-speed.description", "Sprint"),
        ["HaulerUpgrades/BoxSlotsUpgrade"] = ("robot.box-slots.name", "robot.box-slots.description", "Inventory"),
        ["HaulerUpgrades/LoadingSpeedUpgrade"] = ("robot.loading-speed.name", "robot.loading-speed.description", "Work Speed"),
    };

    public static readonly List<UpgradeGroup> UpgradeGroups = BuildGroups();

    private static List<UpgradeGroup> BuildGroups()
    {
        var defs = new List<UpgradeDef>();
        foreach (var raw in UpgradeTable.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            var p = line.Split('|');
            var lv = p[4].Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(x =>
            {
                var cv = x.Split(':');
                return (double.Parse(cv[0], CultureInfo.InvariantCulture), double.Parse(cv[1], CultureInfo.InvariantCulture));
            }).ToArray();
            // tables whose first entry already costs money list levels 1..n – add an unknown level-0 base value
            if (lv.Length > 0 && lv[0].Item1 != 0) lv = new[] { (0.0, double.NaN) }.Concat(lv).ToArray();
            defs.Add(new UpgradeDef(p[0], p[1], p[2], p[5], p[6], int.Parse(p[3]), lv));
        }
        return GroupMeta.Select(g => new UpgradeGroup(g.Key, g.De, g.En, g.Glyph, C(g.Color), g.Tool,
            defs.Where(d => d.Key.StartsWith(g.Key + "/")).ToList(), g.NameKey)).ToList();
    }

    public static UpgradeDef FindUpgrade(string key) => UpgradeGroups.SelectMany(g => g.Upgrades).FirstOrDefault(u => u.Key == key);

    // ------------------------------------------------------------------ achievements
    public static string AchievementTitle(string uid)
    {
        var words = uid.Replace("'", "’").Split('_', StringSplitOptions.RemoveEmptyEntries);
        var small = new HashSet<string> { "a", "the", "with", "on", "in", "but", "to", "it", "of", "you", "is", "are" };
        return string.Join(" ", words.Select((w, i) => i > 0 && small.Contains(w) ? w : char.ToUpper(w[0]) + w[1..]));
    }
}
