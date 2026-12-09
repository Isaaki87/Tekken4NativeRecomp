// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Tekken 4 Native Recomp contributors
//
// Launcher texts in the five languages of the game disc. The game's own texts are never translated here: the
// chosen language is given to the game as the console language, and the game shows its own text.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace T4Launcher {

public static class Lang {
    // Order of every row below.
    public static readonly string[] Codes = { "en", "es", "fr", "de", "it" };
    public static readonly string[] Names = { "English", "Español", "Français", "Deutsch", "Italiano" };
    public static string Current = "en";

    // "" (never chosen) follows Windows when it is one of the five, else English.
    public static string Effective(string code) {
        if (!string.IsNullOrEmpty(code) && Codes.Contains(code)) return code;
        var win = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return Codes.Contains(win) ? win : "en";
    }

    public static string T(string key, params object[] args) {
        string[] row;
        if (!Texts.TryGetValue(key, out row)) return key;
        var s = row[Math.Max(0, Array.IndexOf(Codes, Current))];
        return args.Length == 0 ? s : string.Format(s, args);
    }

    // Rows without five non-empty texts, or whose {n} placeholders differ between languages.
    public static IEnumerable<string> Problems() {
        foreach (var kv in Texts) {
            if (kv.Value.Length != Codes.Length || kv.Value.Any(string.IsNullOrWhiteSpace)) { yield return kv.Key + ": not 5 texts"; continue; }
            var first = string.Join(",", System.Text.RegularExpressions.Regex.Matches(kv.Value[0], "\\{\\d\\}").Cast<System.Text.RegularExpressions.Match>()
                                                .Select(m => m.Value).OrderBy(x => x));
            foreach (var s in kv.Value) {
                var these = string.Join(",", System.Text.RegularExpressions.Regex.Matches(s, "\\{\\d\\}").Cast<System.Text.RegularExpressions.Match>()
                                                   .Select(m => m.Value).OrderBy(x => x));
                if (these != first) { yield return kv.Key + ": placeholders differ"; break; }
            }
        }
    }

    static readonly Dictionary<string, string[]> Texts =new Dictionary<string, string[]> {
        {"subtitle", new[] {"Native PC version, from your own disc", "Versión nativa para PC, a partir de tu propio disco",
            "Version PC native, à partir de votre propre disque", "Native PC-Version, aus deiner eigenen Disc",
            "Versione PC nativa, dal tuo disco"}},
        {"nav_game", new[] {"Game", "Juego", "Jeu", "Spiel", "Gioco"}},
        {"nav_display", new[] {"Display and sound", "Pantalla y sonido", "Affichage et son", "Bild und Ton", "Schermo e audio"}},
        {"nav_controls", new[] {"Controls", "Controles", "Commandes", "Steuerung", "Comandi"}},
        {"nav_about", new[] {"About", "Acerca de", "À propos", "Info", "Informazioni"}},
        {"iso_label", new[] {"Disc image (ISO)", "Imagen del disco (ISO)", "Image du disque (ISO)", "Disc-Abbild (ISO)", "Immagine del disco (ISO)"}},
        {"iso_choose", new[] {"Choose ISO…", "Elegir ISO…", "Choisir l'ISO…", "ISO wählen…", "Scegli ISO…"}},
        {"iso_filter", new[] {"Disc images", "Imágenes de disco", "Images de disque", "Disc-Abbilder", "Immagini disco"}},
        {"iso_none", new[] {"No disc image selected. Choose the ISO of your Tekken 4 disc (PAL, SCES-50878).",
            "No hay imagen seleccionada. Elige la ISO de tu disco de Tekken 4 (PAL, SCES-50878).",
            "Aucune image choisie. Choisissez l'ISO de votre disque Tekken 4 (PAL, SCES-50878).",
            "Kein Abbild gewählt. Wähle die ISO deiner Tekken-4-Disc (PAL, SCES-50878).",
            "Nessuna immagine scelta. Scegli la ISO del tuo disco di Tekken 4 (PAL, SCES-50878)."}},
        {"st_checking", new[] {"Checking the disc image…", "Comprobando la imagen del disco…", "Vérification de l'image du disque…",
            "Disc-Abbild wird geprüft…", "Controllo dell'immagine del disco…"}},
        {"st_hashing", new[] {"Verifying integrity (first time only)… {0} %", "Verificando la integridad (solo la primera vez)… {0} %",
            "Vérification de l'intégrité (la première fois seulement)… {0} %", "Integrität wird geprüft (nur beim ersten Mal)… {0} %",
            "Verifica dell'integrità (solo la prima volta)… {0} %"}},
        {"st_preparing", new[] {"Preparing…", "Preparando…", "Préparation…", "Wird vorbereitet…", "Preparazione…"}},
        {"st_ready", new[] {"Ready: Tekken 4 PAL (SCES-50878) v1.00, verified.", "Listo: Tekken 4 PAL (SCES-50878) v1.00, verificado.",
            "Prêt : Tekken 4 PAL (SCES-50878) v1.00, vérifié.", "Bereit: Tekken 4 PAL (SCES-50878) v1.00, geprüft.",
            "Pronto: Tekken 4 PAL (SCES-50878) v1.00, verificato."}},
        {"err_notfound", new[] {"The disc image cannot be found: {0}", "No se encuentra la imagen del disco: {0}",
            "Image du disque introuvable : {0}", "Das Disc-Abbild wurde nicht gefunden: {0}", "Immagine del disco non trovata: {0}"}},
        {"err_format", new[] {"Files of type {0} are not supported. Use a 1:1 ISO image of the disc (.iso).",
            "Los archivos {0} no son compatibles. Usa una imagen ISO 1:1 del disco (.iso).",
            "Les fichiers {0} ne sont pas pris en charge. Utilisez une image ISO 1:1 du disque (.iso).",
            "Dateien vom Typ {0} werden nicht unterstützt. Verwende ein 1:1-ISO-Abbild der Disc (.iso).",
            "I file {0} non sono supportati. Usa un'immagine ISO 1:1 del disco (.iso)."}},
        {"err_size", new[] {"This is not the supported disc image: {0} bytes, expected {1} (Tekken 4 PAL, SCES-50878, v1.00).",
            "No es la imagen compatible: {0} bytes, se esperaban {1} (Tekken 4 PAL, SCES-50878, v1.00).",
            "Ce n'est pas l'image prise en charge : {0} octets, {1} attendus (Tekken 4 PAL, SCES-50878, v1.00).",
            "Das ist nicht das unterstützte Abbild: {0} Bytes, erwartet {1} (Tekken 4 PAL, SCES-50878, v1.00).",
            "Non è l'immagine supportata: {0} byte, attesi {1} (Tekken 4 PAL, SCES-50878, v1.00)."}},
        {"err_struct", new[] {"The file is not a valid PS2 disc image ({0}).", "El archivo no es una imagen válida de disco de PS2 ({0}).",
            "Le fichier n'est pas une image valide de disque PS2 ({0}).", "Die Datei ist kein gültiges PS2-Disc-Abbild ({0}).",
            "Il file non è un'immagine valida di disco PS2 ({0})."}},
        {"err_game", new[] {"This disc image is not Tekken 4 PAL (SCES-50878) v1.00 ({0}).",
            "Esta imagen no es Tekken 4 PAL (SCES-50878) v1.00 ({0}).",
            "Cette image n'est pas Tekken 4 PAL (SCES-50878) v1.00 ({0}).",
            "Dieses Abbild ist nicht Tekken 4 PAL (SCES-50878) v1.00 ({0}).",
            "Questa immagine non è Tekken 4 PAL (SCES-50878) v1.00 ({0})."}},
        {"err_hash", new[] {"The disc image is damaged or modified (its SHA-256 does not match). Make a new 1:1 dump of your disc.",
            "La imagen está dañada o modificada (su SHA-256 no coincide). Haz un volcado 1:1 nuevo de tu disco.",
            "L'image est endommagée ou modifiée (son SHA-256 ne correspond pas). Refaites une copie 1:1 de votre disque.",
            "Das Abbild ist beschädigt oder verändert (SHA-256 stimmt nicht). Erstelle ein neues 1:1-Abbild deiner Disc.",
            "L'immagine è danneggiata o modificata (lo SHA-256 non corrisponde). Crea una nuova copia 1:1 del disco."}},
        {"err_read", new[] {"The disc image could not be read: {0}", "No se pudo leer la imagen del disco: {0}",
            "Impossible de lire l'image du disque : {0}", "Das Disc-Abbild konnte nicht gelesen werden: {0}",
            "Impossibile leggere l'immagine del disco: {0}"}},
        {"err_engine", new[] {"The game engine is missing ({0}). Extract the whole package again.",
            "Falta el motor del juego ({0}). Vuelve a extraer el paquete completo.",
            "Le moteur du jeu est absent ({0}). Réextrayez le paquet complet.",
            "Die Spiel-Engine fehlt ({0}). Entpacke das ganze Paket erneut.",
            "Manca il motore del gioco ({0}). Estrai di nuovo il pacchetto completo."}},
        {"err_integrity", new[] {"A file of the game engine was modified or does not belong to this package ({0}). Extract the whole package again.",
            "Un archivo del motor del juego se ha modificado o no pertenece a este paquete ({0}). Vuelve a extraer el paquete completo.",
            "Un fichier du moteur du jeu a été modifié ou n'appartient pas à ce paquet ({0}). Réextrayez le paquet complet.",
            "Eine Datei der Spiel-Engine wurde verändert oder gehört nicht zu diesem Paket ({0}). Entpacke das ganze Paket erneut.",
            "Un file del motore del gioco è stato modificato o non appartiene a questo pacchetto ({0}). Estrai di nuovo il pacchetto completo."}},
        {"err_start", new[] {"The game could not be started: {0}", "No se pudo iniciar el juego: {0}", "Impossible de lancer le jeu : {0}",
            "Das Spiel konnte nicht gestartet werden: {0}", "Impossibile avviare il gioco: {0}"}},
        {"err_exit", new[] {"The game closed with an error (code {0}). Details: {1}", "El juego se cerró con un error (código {0}). Detalles: {1}",
            "Le jeu s'est fermé avec une erreur (code {0}). Détails : {1}", "Das Spiel wurde mit einem Fehler beendet (Code {0}). Details: {1}",
            "Il gioco si è chiuso con un errore (codice {0}). Dettagli: {1}"}},
        {"err_save", new[] {"The settings could not be saved: {0}", "No se pudieron guardar los ajustes: {0}",
            "Impossible d'enregistrer les réglages : {0}", "Die Einstellungen konnten nicht gespeichert werden: {0}",
            "Impossibile salvare le impostazioni: {0}"}},
        {"err_settings_old", new[] {"The previous settings file could not be read; it was kept aside and defaults are used.",
            "No se pudo leer el archivo de ajustes anterior; se ha guardado aparte y se usan los valores predeterminados.",
            "Le fichier de réglages précédent était illisible ; il a été mis de côté et les valeurs par défaut sont utilisées.",
            "Die bisherige Einstellungsdatei war nicht lesbar; sie wurde beiseitegelegt, es gelten die Standardwerte.",
            "Il file di impostazioni precedente non era leggibile; è stato messo da parte e si usano i valori predefiniti."}},
        {"play", new[] {"PLAY", "JUGAR", "JOUER", "SPIELEN", "GIOCA"}},
        {"playing", new[] {"Playing… (this window comes back when the game closes)", "Jugando… (esta ventana vuelve al cerrar el juego)",
            "En jeu… (cette fenêtre revient à la fermeture du jeu)", "Spiel läuft… (dieses Fenster kehrt nach dem Spiel zurück)",
            "In gioco… (questa finestra torna alla chiusura del gioco)"}},
        {"language", new[] {"Language", "Idioma", "Langue", "Sprache", "Lingua"}},
        {"language_note", new[] {"Language of this window and of the game (menus, texts and subtitles), applied when the game starts.",
            "Idioma de esta ventana y del juego (menús, textos y subtítulos); se aplica al iniciar el juego.",
            "Langue de cette fenêtre et du jeu (menus, textes et sous-titres), appliquée au lancement du jeu.",
            "Sprache dieses Fensters und des Spiels (Menüs, Texte und Untertitel), gilt beim Spielstart.",
            "Lingua di questa finestra e del gioco (menu, testi e sottotitoli), applicata all'avvio del gioco."}},
        {"mode_note", new[] {"60 Hz with 4:3 is the game's original progressive mode (480p): the reference, and the one to come back to if anything looks wrong.",
            "60 Hz con 4:3 es el modo progresivo original del juego (480p): la referencia, y al que volver si algo no se ve bien.",
            "60 Hz avec 4:3 est le mode progressif d'origine du jeu (480p) : la référence, et celui auquel revenir en cas de doute.",
            "60 Hz mit 4:3 ist der ursprüngliche Progressiv-Modus des Spiels (480p): die Referenz, zu der man bei Problemen zurückkehrt.",
            "60 Hz con 4:3 è la modalità progressiva originale del gioco (480p): il riferimento, a cui tornare se qualcosa non va."}},
        {"refresh", new[] {"Refresh rate", "Frecuencia", "Fréquence", "Bildfrequenz", "Frequenza"}},
        {"refresh_60", new[] {"60 Hz progressive (480p, original)", "60 Hz progresivo (480p, original)", "60 Hz progressif (480p, d'origine)",
            "60 Hz progressiv (480p, Original)", "60 Hz progressivo (480p, originale)"}},
        {"refresh_50", new[] {"50 Hz progressive (PAL timing)", "50 Hz progresivo (temporización PAL)", "50 Hz progressif (rythme PAL)",
            "50 Hz progressiv (PAL-Takt)", "50 Hz progressivo (tempi PAL)"}},
        {"refresh_note", new[] {"50 Hz runs the game's PAL 50 Hz mode exactly (its own speed and timing), shown whole and progressive instead of interlaced. Use a display that can show 50 Hz, or VRR, for the smoothest picture.",
            "50 Hz ejecuta exactamente el modo PAL 50 Hz del juego (su propia velocidad y temporización), mostrado completo y progresivo en lugar de entrelazado. Para la imagen más fluida, usa una pantalla capaz de 50 Hz o con VRR.",
            "50 Hz exécute exactement le mode PAL 50 Hz du jeu (sa propre vitesse et son rythme), affiché entier et progressif au lieu d'entrelacé. Pour l'image la plus fluide, utilisez un écran capable de 50 Hz ou VRR.",
            "50 Hz führt den PAL-50-Hz-Modus des Spiels exakt aus (eigene Geschwindigkeit und Taktung), vollständig und progressiv statt im Zeilensprung angezeigt. Am flüssigsten auf einem Bildschirm mit 50 Hz oder VRR.",
            "50 Hz esegue esattamente la modalità PAL 50 Hz del gioco (velocità e tempi propri), mostrata intera e progressiva invece che interlacciata. Per l'immagine più fluida usa uno schermo a 50 Hz o con VRR."}},
        {"aspect", new[] {"Picture format", "Formato de imagen", "Format d'image", "Bildformat", "Formato immagine"}},
        {"aspect_43", new[] {"4:3 (original)", "4:3 (original)", "4:3 (d'origine)", "4:3 (Original)", "4:3 (originale)"}},
        {"aspect_169", new[] {"16:9 widescreen (experimental)", "16:9 panorámico (experimental)", "16:9 panoramique (expérimental)",
            "16:9 Breitbild (experimentell)", "16:9 panoramico (sperimentale)"}},
        {"aspect_note", new[] {"16:9 widens the 3D view to the sides (same vertical view, same camera and gameplay). Menus and videos stay 4:3 with bars. Known limitation: the fight HUD and texts drawn over 3D scenes are still stretched.",
            "16:9 amplía la vista 3D hacia los lados (misma vista vertical, misma cámara y jugabilidad). Menús y vídeos quedan en 4:3 con bandas. Limitación conocida: el HUD del combate y los textos sobre escenas 3D aún aparecen estirados.",
            "16:9 élargit la vue 3D sur les côtés (même vue verticale, même caméra et même jeu). Menus et vidéos restent en 4:3 avec bandes. Limite connue : l'interface du combat et les textes sur les scènes 3D restent étirés.",
            "16:9 erweitert die 3D-Ansicht seitlich (gleiche vertikale Sicht, gleiche Kamera und Spielmechanik). Menüs und Videos bleiben 4:3 mit Balken. Bekannte Einschränkung: Kampf-HUD und Texte über 3D-Szenen erscheinen noch gestreckt.",
            "16:9 allarga la vista 3D ai lati (stessa vista verticale, stessa telecamera e giocabilità). Menu e video restano in 4:3 con bande. Limite noto: l'HUD del combattimento e i testi sulle scene 3D appaiono ancora allungati."}},
        {"display", new[] {"Display", "Pantalla", "Affichage", "Bild", "Schermo"}},
        {"fullscreen", new[] {"Fullscreen", "Pantalla completa", "Plein écran", "Vollbild", "Schermo intero"}},
        {"fs_note", new[] {"While playing, F11 switches between window and fullscreen; Esc closes the game.",
            "Durante el juego, F11 alterna ventana y pantalla completa; Esc cierra el juego.",
            "En jeu, F11 bascule entre fenêtre et plein écran ; Échap ferme le jeu.",
            "Im Spiel wechselt F11 zwischen Fenster und Vollbild; Esc beendet das Spiel.",
            "Durante il gioco, F11 alterna finestra e schermo intero; Esc chiude il gioco."}},
        {"vsync", new[] {"VSync (wait for the monitor's refresh)", "VSync (esperar al refresco del monitor)",
            "VSync (attendre le rafraîchissement de l'écran)", "VSync (auf die Bildwiederholung warten)",
            "VSync (attendi l'aggiornamento del monitor)"}},
        {"vsync_note", new[] {"Off: lowest latency, the game keeps its own 60 Hz pace. On: no tearing on monitors that are not 60 Hz-friendly.",
            "Desactivado: menor latencia, el juego mantiene su propio ritmo de 60 Hz. Activado: sin cortes de imagen en monitores poco compatibles con 60 Hz.",
            "Désactivé : latence minimale, le jeu garde son propre rythme de 60 Hz. Activé : pas de déchirure sur les écrans peu adaptés au 60 Hz.",
            "Aus: geringste Latenz, das Spiel hält seinen eigenen 60-Hz-Takt. An: kein Tearing auf Monitoren, die mit 60 Hz schlecht umgehen.",
            "Disattivato: latenza minima, il gioco mantiene il proprio ritmo di 60 Hz. Attivato: niente tearing sui monitor poco adatti ai 60 Hz."}},
        {"sound", new[] {"Sound", "Sonido", "Son", "Ton", "Audio"}},
        {"audio_on", new[] {"Sound on", "Sonido activado", "Son activé", "Ton an", "Audio attivo"}},
        {"volume", new[] {"Volume: {0} %", "Volumen: {0} %", "Volume : {0} %", "Lautstärke: {0} %", "Volume: {0} %"}},
        {"gamepads", new[] {"Gamepads", "Mandos", "Manettes", "Gamepads", "Controller"}},
        {"detect", new[] {"Detect gamepads", "Detectar mandos", "Détecter les manettes", "Gamepads erkennen", "Rileva controller"}},
        {"detecting", new[] {"Looking for gamepads…", "Buscando mandos…", "Recherche des manettes…", "Gamepads werden gesucht…",
            "Ricerca dei controller…"}},
        {"pads_none", new[] {"No gamepad detected. You can play with the keyboard, or connect one and detect again.",
            "No se detecta ningún mando. Puedes jugar con el teclado o conectar uno y volver a detectar.",
            "Aucune manette détectée. Vous pouvez jouer au clavier, ou en brancher une et relancer la détection.",
            "Kein Gamepad erkannt. Du kannst mit der Tastatur spielen oder eins anschließen und erneut suchen.",
            "Nessun controller rilevato. Puoi giocare con la tastiera, oppure collegarne uno e rilevare di nuovo."}},
        {"pads_found", new[] {"Detected: {0}", "Detectados: {0}", "Détectées : {0}", "Erkannt: {0}", "Rilevati: {0}"}},
        {"p1pad", new[] {"Player 1 gamepad", "Mando del jugador 1", "Manette du joueur 1", "Gamepad für Spieler 1", "Controller del giocatore 1"}},
        {"auto", new[] {"Automatic (first connected)", "Automático (el primero conectado)", "Automatique (la première branchée)",
            "Automatisch (das zuerst angeschlossene)", "Automatico (il primo collegato)"}},
        {"p2note", new[] {"Another gamepad is player 2. Gamepads can be connected or disconnected while playing.",
            "Otro mando es el jugador 2. Los mandos se pueden conectar y desconectar durante el juego.",
            "Une autre manette sert au joueur 2. Les manettes peuvent être branchées ou débranchées en jeu.",
            "Ein weiteres Gamepad ist Spieler 2. Gamepads können während des Spiels an- und abgesteckt werden.",
            "Un altro controller è il giocatore 2. I controller si possono collegare e scollegare durante il gioco."}},
        {"padmap", new[] {"Gamepad buttons (both players)", "Botones del mando (ambos jugadores)", "Boutons de la manette (deux joueurs)",
            "Gamepad-Tasten (beide Spieler)", "Pulsanti del controller (entrambi i giocatori)"}},
        {"padmap_note", new[] {"L2 and R2 are the analogue triggers. Positions: A = bottom, B = right, X = left, Y = top.",
            "L2 y R2 son los gatillos analógicos. Posiciones: A = abajo, B = derecha, X = izquierda, Y = arriba.",
            "L2 et R2 sont les gâchettes analogiques. Positions : A = bas, B = droite, X = gauche, Y = haut.",
            "L2 und R2 sind die analogen Trigger. Positionen: A = unten, B = rechts, X = links, Y = oben.",
            "L2 e R2 sono i grilletti analogici. Posizioni: A = basso, B = destra, X = sinistra, Y = alto."}},
        {"keyboard", new[] {"Keyboard (player 1)", "Teclado (jugador 1)", "Clavier (joueur 1)", "Tastatur (Spieler 1)", "Tastiera (giocatore 1)"}},
        {"keyboard_note", new[] {"Click a key, then press the new one. Left stick: I, J, K, L.",
            "Pulsa sobre una tecla y después la nueva. Stick izquierdo: I, J, K, L.",
            "Cliquez sur une touche, puis appuyez sur la nouvelle. Stick gauche : I, J, K, L.",
            "Klicke auf eine Taste und drücke dann die neue. Linker Stick: I, J, K, L.",
            "Fai clic su un tasto, poi premi quello nuovo. Stick sinistro: I, J, K, L."}},
        {"press_key", new[] {"Press a key…", "Pulsa una tecla…", "Appuyez sur une touche…", "Taste drücken…", "Premi un tasto…"}},
        {"key_reserved", new[] {"Esc and F11 are reserved (close the game, fullscreen).", "Esc y F11 están reservadas (cerrar el juego, pantalla completa).",
            "Échap et F11 sont réservées (fermer le jeu, plein écran).", "Esc und F11 sind reserviert (Spiel beenden, Vollbild).",
            "Esc e F11 sono riservati (chiudi il gioco, schermo intero)."}},
        {"key_unsupported", new[] {"That key cannot be used.", "Esa tecla no se puede usar.", "Cette touche ne peut pas être utilisée.",
            "Diese Taste kann nicht verwendet werden.", "Quel tasto non si può usare."}},
        {"none", new[] {"(none)", "(ninguna)", "(aucune)", "(keine)", "(nessuno)"}},
        {"reset", new[] {"Restore defaults", "Restaurar valores predeterminados", "Rétablir les valeurs par défaut", "Standardwerte",
            "Ripristina predefiniti"}},
        {"btn_up", new[] {"Up", "Arriba", "Haut", "Oben", "Su"}},
        {"btn_down", new[] {"Down", "Abajo", "Bas", "Unten", "Giù"}},
        {"btn_left", new[] {"Left", "Izquierda", "Gauche", "Links", "Sinistra"}},
        {"btn_right", new[] {"Right", "Derecha", "Droite", "Rechts", "Destra"}},
        {"btn_cross", new[] {"Cross", "Equis (cruz)", "Croix", "Kreuz", "Croce"}},
        {"btn_circle", new[] {"Circle", "Círculo", "Rond", "Kreis", "Cerchio"}},
        {"btn_square", new[] {"Square", "Cuadrado", "Carré", "Quadrat", "Quadrato"}},
        {"btn_triangle", new[] {"Triangle", "Triángulo", "Triangle", "Dreieck", "Triangolo"}},
        {"btn_l1", new[] {"L1", "L1", "L1", "L1", "L1"}},
        {"btn_r1", new[] {"R1", "R1", "R1", "R1", "R1"}},
        {"btn_l2", new[] {"L2", "L2", "L2", "L2", "L2"}},
        {"btn_r2", new[] {"R2", "R2", "R2", "R2", "R2"}},
        {"btn_l3", new[] {"L3", "L3", "L3", "L3", "L3"}},
        {"btn_r3", new[] {"R3", "R3", "R3", "R3", "R3"}},
        {"btn_start", new[] {"Start", "Start", "Start", "Start", "Start"}},
        {"btn_select", new[] {"Select", "Select", "Select", "Select", "Select"}},
        {"about_version", new[] {"Version {0}", "Versión {0}", "Version {0}", "Version {0}", "Versione {0}"}},
        {"about_engine", new[] {"Engine: {0}", "Motor: {0}", "Moteur : {0}", "Engine: {0}", "Motore: {0}"}},
        {"about_missing", new[] {"not found", "no encontrado", "introuvable", "nicht gefunden", "non trovato"}},
        {"about_text", new[] {
            "Static recompilation of Tekken 4 (PAL) for PC with IronGS (Vulkan). It needs your own copy of the disc: no game data is included or downloaded. Tekken 4 is © Bandai Namco Entertainment; this project is not affiliated with or endorsed by it. Licences: see the licences folder.",
            "Recompilación estática de Tekken 4 (PAL) para PC con IronGS (Vulkan). Necesita tu propia copia del disco: no incluye ni descarga datos del juego. Tekken 4 es © Bandai Namco Entertainment; este proyecto no está afiliado ni respaldado por ella. Licencias: ver la carpeta de licencias.",
            "Recompilation statique de Tekken 4 (PAL) pour PC avec IronGS (Vulkan). Votre propre copie du disque est nécessaire : aucune donnée du jeu n'est incluse ni téléchargée. Tekken 4 est © Bandai Namco Entertainment ; ce projet n'y est ni affilié ni approuvé par elle. Licences : voir le dossier des licences.",
            "Statische Rekompilierung von Tekken 4 (PAL) für PC mit IronGS (Vulkan). Du brauchst deine eigene Disc: Spieldaten sind weder enthalten noch werden sie heruntergeladen. Tekken 4 ist © Bandai Namco Entertainment; dieses Projekt ist weder verbunden noch von ihr unterstützt. Lizenzen: siehe Lizenzordner.",
            "Ricompilazione statica di Tekken 4 (PAL) per PC con IronGS (Vulkan). Serve la tua copia del disco: nessun dato del gioco è incluso o scaricato. Tekken 4 è © Bandai Namco Entertainment; questo progetto non è affiliato né approvato da essa. Licenze: vedi la cartella delle licenze."}},
        {"open_data", new[] {"Open data folder", "Abrir carpeta de datos", "Ouvrir le dossier des données", "Datenordner öffnen", "Apri cartella dati"}},
        {"open_logs", new[] {"Open logs folder", "Abrir carpeta de registros", "Ouvrir le dossier des journaux", "Protokollordner öffnen",
            "Apri cartella log"}},
        {"close_on_play", new[] {"Close this window when the game starts", "Cerrar esta ventana al iniciar el juego",
            "Fermer cette fenêtre au lancement du jeu", "Dieses Fenster beim Spielstart schließen", "Chiudi questa finestra all'avvio del gioco"}},
        {"data_note", new[] {"Settings, memory card (with automatic copies) and logs: {0}", "Ajustes, tarjeta de memoria (con copias automáticas) y registros: {0}",
            "Réglages, carte mémoire (avec copies automatiques) et journaux : {0}", "Einstellungen, Memory Card (mit automatischen Kopien) und Protokolle: {0}",
            "Impostazioni, memory card (con copie automatiche) e log: {0}"}},
    };
}
}
