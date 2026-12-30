using Meitou.Modding;

namespace PersonalityQuirks;

internal static class Spanish
{
    internal static void Register(ModContext context) => context.AddTranslations("es", new Dictionary<string, string>
    {
        ["Player stat effects"] = "Efectos en las habilidades del jugador",
        ["NPC stat effects"] = "Efectos en las habilidades de los NPC",
        ["Player panic"] = "Pánico del jugador",
        ["NPC panic"] = "Pánico de los NPC",
        ["Only badly injured Fearful characters can panic in combat."] =
            "Solo los personajes temerosos con heridas graves pueden huir del combate por pánico.",
        ["Fearful NPCs can panic in combat regardless of injury."] =
            "Los NPC temerosos pueden huir del combate aunque estén ilesos.",
        ["A steady guard makes incoming blows easier to block."] = "Una guardia firme facilita bloquear los golpes enemigos.",
        ["Moves quietly and is harder to detect while sneaking."] = "Se mueve con discreción y es más difícil de detectar en sigilo.",
        ["Solves research problems more quickly."] = "Su ingenio le permite avanzar más rápido en las investigaciones.",
        ["Excels at physical work such as mining stone or iron."] = "Destaca en el trabajo físico, como extraer piedra o hierro.",
        ["Holds a firm guard in close combat, making it easier to block attacks."] = "Mantiene la guardia en combate cuerpo a cuerpo y bloquea ataques con mayor facilidad.",
        ["Every 5 seconds in combat, there is a 25% chance to flee for 10 seconds. After panic begins, another episode cannot start for 25 seconds."] = "Cada 5 segundos de combate tiene un 25% de probabilidad de huir durante 10 segundos. Desde el inicio del pánico deben pasar 25 segundos antes de que vuelva a ocurrir.",
        ["Skilled at treating wounds but less effective at knocking someone out."] = "Se le da bien tratar heridas, pero le cuesta dejar inconsciente a alguien.",
        ["Strikes with precision, making melee attacks harder to block."] = "Golpea con precisión y dificulta que el rival bloquee sus ataques cuerpo a cuerpo.",
        ["Goes on the offensive and leaves gaps in the guard. Hits are easier to land, but incoming blows are harder to block."] = "Se lanza al ataque y descuida la guardia. Le resulta más fácil acertar sus golpes, pero le cuesta bloquear los del rival.",
        ["This personality has no special effect."] = "Esta personalidad no tiene efectos especiales.",
        ["Passive effect"] = "Efecto pasivo",
        ["Quirk"] = "Rasgo",
        ["Personality"] = "Personalidad",
        ["None"] = "Sin personalidad",
        ["Unknown"] = "Desconocida",
        ["Honorable"] = "Honorable",
        ["Traitorous"] = "Traicionera",
        ["Smart"] = "Inteligente",
        ["Dumb"] = "Torpe",
        ["Brave"] = "Valiente",
        ["Fearful"] = "Temerosa",
        ["Warm / Kind"] = "Amable",
        ["Cold / Cruel"] = "Fría / Cruel",
        ["Normal"] = "Normal",
        ["Maniacal"] = "Maníaca",
        ["Melee defence +5%"] = "Defensa cuerpo a cuerpo +5%",
        ["Stealth +10%"] = "Sigilo +10%",
        ["Science +10%"] = "Ciencia +10%",
        ["Labouring +10%"] = "Trabajo manual +10%",
        ["Melee defence +10%"] = "Defensa cuerpo a cuerpo +10%",
        ["Dodge +10%"] = "Esquiva +10%",
        ["Medic +10%, assassination -5%"] = "Medicina +10%, asesinato -5%",
        ["Melee attack +5%"] = "Ataque cuerpo a cuerpo +5%",
        ["Melee attack +10%, defence -10%"] = "Ataque cuerpo a cuerpo +10%, defensa -10%",
        ["No passive effect"] = "Sin efecto pasivo",
        ["Stat effects disabled"] = "Efectos pasivos desactivados",
        ["Panic disabled"] = "Pánico desactivado",
        ["May flee in combat when badly injured."] = "Puede huir del combate si sufre heridas graves.",
        ["May flee in combat."] = "Puede huir del combate."
    });
}
