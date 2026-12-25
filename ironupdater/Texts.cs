// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Isaaki87
// Texts of IronUpdater: English, Spanish, French, German, Italian. The launcher uses the reasons too.
using System;
using System.Collections.Generic;

namespace IronUpdater {

public static class Texts {
    public static readonly string[] Codes = { "en", "es", "fr", "de", "it" };
    public static string Lang = "en";

    public static string T(string key) {
        string[] row;
        if (!Rows.TryGetValue(key, out row)) row = Rows["unknown"];
        return row[Math.Max(0, Array.IndexOf(Codes, Lang))];
    }
    public static string Of(Exception x) { var u = x as UpdateException; return T(u == null ? "unknown" : u.Key); }

    public static readonly Dictionary<string, string[]> Rows = new Dictionary<string, string[]> {
        // screens
        {"checking", new[] {"Looking for a new version…", "Buscando una versión nueva…", "Recherche d'une nouvelle version…", "Suche nach einer neuen Version…", "Ricerca di una nuova versione…"}},
        {"found", new[] {"There is a new version", "Hay una versión nueva", "Une nouvelle version est disponible", "Neue Version verfügbar", "È disponibile una nuova versione"}},
        {"none", new[] {"You have the latest version", "Tienes la última versión", "Vous avez la dernière version", "Du hast die neueste Version", "Hai l'ultima versione"}},
        {"installed", new[] {"Installed", "Instalada", "Installée", "Installiert", "Installata"}},
        {"new", new[] {"New", "Nueva", "Nouvelle", "Neu", "Nuova"}},
        {"downloading", new[] {"Downloading…", "Descargando…", "Téléchargement…", "Wird heruntergeladen…", "Download in corso…"}},
        {"unpacking", new[] {"Checking the package…", "Comprobando el paquete…", "Vérification du paquet…", "Paket wird geprüft…", "Verifica del pacchetto…"}},
        {"making", new[] {"Making the game engine from your disc…", "Creando el motor del juego desde tu disco…", "Création du moteur du jeu depuis votre disque…", "Spiel-Engine wird aus deiner Disc erstellt…", "Creazione del motore di gioco dal tuo disco…"}},
        {"waiting", new[] {"Closing the launcher…", "Cerrando el launcher…", "Fermeture du lanceur…", "Launcher wird geschlossen…", "Chiusura del launcher…"}},
        {"installing", new[] {"Installing…", "Instalando…", "Installation…", "Wird installiert…", "Installazione…"}},
        {"recovering", new[] {"Undoing an unfinished update…", "Deshaciendo una actualización a medias…", "Annulation d'une mise à jour inachevée…", "Unvollständiges Update wird rückgängig gemacht…", "Annullamento di un aggiornamento incompleto…"}},
        {"goingBack", new[] {"Going back to the previous version…", "Volviendo a la versión anterior…", "Retour à la version précédente…", "Rückkehr zur vorherigen Version…", "Ritorno alla versione precedente…"}},
        {"dontClose", new[] {"Do not turn off the computer.", "No apagues el equipo.", "N'éteignez pas l'ordinateur.", "Schalte den Computer nicht aus.", "Non spegnere il computer."}},
        {"done", new[] {"Update installed", "Actualización instalada", "Mise à jour installée", "Update installiert", "Aggiornamento installato"}},
        {"recovered", new[] {"Version in use:", "Versión en uso:", "Version utilisée :", "Verwendete Version:", "Versione in uso:"}},
        {"failed", new[] {"The update could not be installed", "No se ha podido actualizar", "La mise à jour a échoué", "Das Update ist fehlgeschlagen", "Aggiornamento non riuscito"}},
        {"same", new[] {"Your version, saves and settings have not changed.", "Tu versión, tus partidas y tus ajustes no han cambiado.", "Votre version, vos sauvegardes et vos réglages n'ont pas changé.", "Deine Version, Spielstände und Einstellungen sind unverändert.", "La tua versione, i salvataggi e le impostazioni non sono cambiati."}},
        {"safe", new[] {"Your saves, settings, cheats and disc image are not touched.", "No se tocan tus partidas, ajustes, trucos ni la imagen del disco.", "Vos sauvegardes, réglages, codes et image disque ne sont pas modifiés.", "Spielstände, Einstellungen, Cheats und Disc-Image bleiben unberührt.", "Salvataggi, impostazioni, trucchi e immagine del disco non vengono toccati."}},
        // buttons
        {"update", new[] {"Update", "Actualizar", "Mettre à jour", "Aktualisieren", "Aggiorna"}},
        {"cancel", new[] {"Cancel", "Cancelar", "Annuler", "Abbrechen", "Annulla"}},
        {"open", new[] {"Open the launcher", "Abrir el launcher", "Ouvrir le lanceur", "Launcher öffnen", "Apri il launcher"}},
        {"retry", new[] {"Try again", "Reintentar", "Réessayer", "Erneut versuchen", "Riprova"}},
        {"close", new[] {"Close", "Cerrar", "Fermer", "Schließen", "Chiudi"}},
        // reasons
        {"unknown", new[] {"Unexpected error. The log is in the .ironupdater folder.", "Error inesperado. El registro está en la carpeta .ironupdater.", "Erreur inattendue. Le journal est dans le dossier .ironupdater.", "Unerwarteter Fehler. Das Protokoll liegt im Ordner .ironupdater.", "Errore imprevisto. Il registro è nella cartella .ironupdater."}},
        {"offline", new[] {"There is no connection to GitHub.", "No hay conexión con GitHub.", "Pas de connexion à GitHub.", "Keine Verbindung zu GitHub.", "Nessuna connessione a GitHub."}},
        {"limited", new[] {"GitHub asks to wait. Try again later.", "GitHub pide esperar. Prueba más tarde.", "GitHub demande d'attendre. Réessayez plus tard.", "GitHub bittet um Geduld. Versuche es später erneut.", "GitHub chiede di attendere. Riprova più tardi."}},
        {"server", new[] {"GitHub gave an answer that is not understood.", "GitHub ha dado una respuesta que no se entiende.", "GitHub a donné une réponse incompréhensible.", "Die Antwort von GitHub ist unverständlich.", "GitHub ha dato una risposta non comprensibile."}},
        {"notOfficial", new[] {"The download is not from the official repository.", "La descarga no viene del repositorio oficial.", "Le téléchargement ne vient pas du dépôt officiel.", "Der Download stammt nicht aus dem offiziellen Repository.", "Il download non proviene dal repository ufficiale."}},
        {"canceled", new[] {"Canceled.", "Cancelado.", "Annulé.", "Abgebrochen.", "Annullato."}},
        {"interrupted", new[] {"The download was cut off. The next attempt goes on from there.", "La descarga se ha cortado. El próximo intento sigue desde ahí.", "Le téléchargement a été interrompu. La prochaine tentative reprendra à cet endroit.", "Der Download wurde unterbrochen. Der nächste Versuch setzt dort fort.", "Il download si è interrotto. Il prossimo tentativo riprenderà da lì."}},
        {"unsigned", new[] {"It is not signed for automatic updates.", "No está firmada para actualizarse sola.", "Elle n'est pas signée pour la mise à jour automatique.", "Sie ist nicht für automatische Updates signiert.", "Non è firmata per l'aggiornamento automatico."}},
        {"badSignature", new[] {"Its signature is not valid. It has not been installed.", "Su firma no es válida. No se ha instalado.", "Sa signature n'est pas valide. Elle n'a pas été installée.", "Die Signatur ist ungültig. Es wurde nichts installiert.", "La sua firma non è valida. Non è stata installata."}},
        {"badPackage", new[] {"The package is damaged or changed. It has not been installed.", "El paquete está dañado o alterado. No se ha instalado.", "Le paquet est endommagé ou modifié. Il n'a pas été installé.", "Das Paket ist beschädigt oder verändert. Es wurde nicht installiert.", "Il pacchetto è danneggiato o alterato. Non è stato installato."}},
        {"tooOld", new[] {"It cannot be installed over your version. Download it by hand.", "No se puede instalar sobre tu versión. Descárgala a mano.", "Elle ne peut pas être installée sur votre version. Téléchargez-la à la main.", "Sie lässt sich nicht über deine Version installieren. Lade sie von Hand herunter.", "Non può essere installata sulla tua versione. Scaricala a mano."}},
        {"tooNew", new[] {"It needs a newer updater. Download it by hand.", "Necesita un actualizador más nuevo. Descárgala a mano.", "Elle demande un programme de mise à jour plus récent. Téléchargez-la à la main.", "Sie braucht einen neueren Updater. Lade sie von Hand herunter.", "Richiede un programma di aggiornamento più recente. Scaricala a mano."}},
        {"needDisc", new[] {"This version makes its engine from your disc. Choose your ISO in the launcher and try again.", "Esta versión crea su motor desde tu disco. Elige tu ISO en el launcher y vuelve a intentarlo.", "Cette version crée son moteur depuis votre disque. Choisissez votre ISO dans le lanceur et réessayez.", "Diese Version erstellt ihre Engine aus deiner Disc. Wähle deine ISO im Launcher und versuche es erneut.", "Questa versione crea il motore dal tuo disco. Scegli la ISO nel launcher e riprova."}},
        {"buildFailed", new[] {"The new engine could not be made on this computer.", "No se ha podido crear el motor nuevo en este equipo.", "Le nouveau moteur n'a pas pu être créé sur cet ordinateur.", "Die neue Engine konnte auf diesem Computer nicht erstellt werden.", "Non è stato possibile creare il nuovo motore su questo computer."}},
        {"noSpace", new[] {"There is not enough free space on the disk.", "No hay espacio libre suficiente en el disco.", "Il n'y a pas assez d'espace libre sur le disque.", "Auf dem Datenträger ist nicht genug Platz frei.", "Non c'è abbastanza spazio libero sul disco."}},
        {"noWrite", new[] {"The game folder cannot be written. Move it out of Program Files.", "No se puede escribir en la carpeta del juego. Sácala de «Archivos de programa».", "Le dossier du jeu n'est pas accessible en écriture. Sortez-le de Program Files.", "In den Spielordner kann nicht geschrieben werden. Verschiebe ihn aus Programme.", "Non si può scrivere nella cartella del gioco. Spostala fuori da Programmi."}},
        {"inUse", new[] {"The game, the launcher or one of their files is open. Close it and try again.", "El juego, el launcher o alguno de sus archivos está abierto. Ciérralo y vuelve a intentarlo.", "Le jeu, le lanceur ou un de leurs fichiers est ouvert. Fermez-le et réessayez.", "Das Spiel, der Launcher oder eine ihrer Dateien ist geöffnet. Schließe sie und versuche es erneut.", "Il gioco, il launcher o uno dei loro file è aperto. Chiudilo e riprova."}},
        {"links", new[] {"The game folder contains links to other places. Nothing has been changed.", "La carpeta del juego contiene enlaces a otros sitios. No se ha cambiado nada.", "Le dossier du jeu contient des liens vers d'autres emplacements. Rien n'a été modifié.", "Der Spielordner enthält Verknüpfungen zu anderen Orten. Es wurde nichts geändert.", "La cartella del gioco contiene collegamenti ad altre posizioni. Non è stato modificato nulla."}},
        {"noTarget", new[] {"The game is not installed in this folder.", "El juego no está instalado en esta carpeta.", "Le jeu n'est pas installé dans ce dossier.", "Das Spiel ist nicht in diesem Ordner installiert.", "Il gioco non è installato in questa cartella."}},
        {"busy", new[] {"Another update is running.", "Hay otra actualización en marcha.", "Une autre mise à jour est en cours.", "Ein anderes Update läuft bereits.", "Un altro aggiornamento è in corso."}},
        {"recoverFirst", new[] {"An earlier update is unfinished. Open the launcher.", "Quedó una actualización a medias. Abre el launcher.", "Une mise à jour précédente est inachevée. Ouvrez le lanceur.", "Ein früheres Update ist unvollständig. Öffne den Launcher.", "Un aggiornamento precedente è incompleto. Apri il launcher."}},
        {"installFailed", new[] {"The files could not be replaced. The previous version is back.", "No se han podido sustituir los archivos. Ha vuelto la versión anterior.", "Les fichiers n'ont pas pu être remplacés. La version précédente est rétablie.", "Die Dateien konnten nicht ersetzt werden. Die vorherige Version ist wiederhergestellt.", "Non è stato possibile sostituire i file. È stata ripristinata la versione precedente."}},
        {"unhealthy", new[] {"The new version did not pass its check. The previous version is back.", "La versión nueva no ha superado su comprobación. Ha vuelto la anterior.", "La nouvelle version n'a pas réussi sa vérification. La précédente est rétablie.", "Die neue Version hat ihre Prüfung nicht bestanden. Die vorherige ist wiederhergestellt.", "La nuova versione non ha superato il controllo. È stata ripristinata la precedente."}},
        {"recoverFailed", new[] {"The previous version could not be put back completely. Extract your package again over the folder: your data are safe.", "No se ha podido recuperar del todo la versión anterior. Extrae de nuevo tu paquete sobre la carpeta: tus datos están a salvo.", "La version précédente n'a pas pu être entièrement rétablie. Extrayez de nouveau votre paquet dans le dossier : vos données sont intactes.", "Die vorherige Version konnte nicht vollständig wiederhergestellt werden. Entpacke dein Paket erneut in den Ordner: Deine Daten sind sicher.", "Non è stato possibile ripristinare del tutto la versione precedente. Estrai di nuovo il pacchetto nella cartella: i tuoi dati sono al sicuro."}},
        {"noPrevious", new[] {"There is no good copy of an earlier version.", "No hay una copia válida de una versión anterior.", "Il n'y a pas de copie valide d'une version précédente.", "Es gibt keine gültige Kopie einer früheren Version.", "Non c'è una copia valida di una versione precedente."}},
    };
}
}
