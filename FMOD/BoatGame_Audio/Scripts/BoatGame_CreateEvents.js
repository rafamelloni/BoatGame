// Script de FMOD Studio para Sink or be Sunk.
// Crea los eventos del juego a partir de los archivos de AudioBotes (disparo de cañón con variaciones y música en loop),
// los asigna al banco Master, guarda y compila (Build) el proyecto.
// Uso: en FMOD Studio -> menú Scripts -> Reload, después Scripts -> BoatGame -> Crear eventos.
// Se puede correr varias veces: los eventos que ya existen no se duplican.

var BASE = "C:/Users/rafam/Downloads/AudioBotes/AudioBotes/";

// nombre, carpeta, archivos, opciones
var EVENTS = [
    {
        folder: "SFX", name: "CannonFire",
        files: ["VFX/Cannon/CannonFire.wav", "VFX/Cannon/CannonFire (1).wav", "VFX/Cannon/CannonFire (2).wav"],
        pitch: 2.5, volume: 2
    },
    {
        // sonido del barco navegando: loop que el juego sube/baja según la velocidad
        folder: "SFX", name: "ShipMove",
        files: ["C:/Users/rafam/Downloads/Movew.wav"],
        loop: true
    },
    {
        // salpicadas del casco mientras navega (cortas, suenan seguido)
        folder: "SFX", name: "WaterSplash",
        files: ["C:/Users/rafam/Downloads/WaterSplashBoat (1).wav", "C:/Users/rafam/Downloads/WaterSplashBoat (2).wav", "C:/Users/rafam/Downloads/WaterSplashBoat (3).wav", "C:/Users/rafam/Downloads/WaterSplashBoat (4).wav"],
        pitch: 3, volume: 3
    },
    {
        // crujidos de madera (largos y fuertes: suenan de vez en cuando)
        folder: "SFX", name: "WoodCrack",
        files: ["C:/Users/rafam/Downloads/Wood Crack (1).wav", "C:/Users/rafam/Downloads/Wood Crack (2).wav", "C:/Users/rafam/Downloads/Wood Crack (3).wav", "C:/Users/rafam/Downloads/Wood Crack (4).wav"],
        pitch: 2, volume: 2
    },
    {
        // viento: loop siempre sonando, el juego lo sube al moverse
        folder: "SFX", name: "Wind",
        files: ["C:/Users/rafam/Downloads/Wind.wav"],
        loop: true
    },
    {
        // vela flameando: feedback fuerte al arrancar a navegar, al girar fuerte y de vez en cuando a velocidad
        folder: "SFX", name: "SailFlutter",
        files: ["C:/Users/rafam/Downloads/FlasgFluttering (1).wav", "C:/Users/rafam/Downloads/FlasgFluttering (2).wav", "C:/Users/rafam/Downloads/FlasgFluttering (3).wav", "C:/Users/rafam/Downloads/FlasgFluttering (4).wav"],
        pitch: 2, volume: 1.5
    },
    {
        // olas rompiendo contra el casco (1 s): más seguido al navegar, de vez en cuando quieto
        folder: "SFX", name: "WavesBreaking",
        files: ["C:/Users/rafam/Downloads/WavesBraking (1).wav", "C:/Users/rafam/Downloads/WavesBraking (2).wav", "C:/Users/rafam/Downloads/WavesBraking (3).wav", "C:/Users/rafam/Downloads/WavesBraking (4).wav"],
        pitch: 2, volume: 2
    },
    {
        // monedas: el pitch lo maneja el juego (sube en escalera con cada moneda seguida),
        // acá solo un random chiquito para que no suenen idénticas
        folder: "SFX", name: "CoinPickup",
        files: ["C:/Users/rafam/Downloads/PickUpCoin (1).wav", "C:/Users/rafam/Downloads/PickUpCoin (2).wav", "C:/Users/rafam/Downloads/PickUpCoin (3).wav", "C:/Users/rafam/Downloads/PickUpCoin (4).wav"],
        pitch: 0.3, volume: 1,
        replace: true // los audios se cambiaron: si el evento ya existe, lo borra y lo vuelve a crear con los nuevos
    },
    {
        folder: "Music", name: "MusicTest",
        files: ["Musica/MusicTest.wav"],
        loop: true
    }
];

function log(msg) { console.log("[BoatGame] " + msg); }

function getFolder(name) {
    var existing = studio.project.lookup("event:/" + name);
    if (existing) return existing;
    var folder = studio.project.create("EventFolder");
    folder.name = name;
    folder.folder = studio.project.workspace.masterEventFolder;
    log("Carpeta creada: " + name);
    return folder;
}

function addRandomizer(sound, property, amount) {
    if (!amount) return;
    try {
        var mod = studio.project.create("RandomizerModulator");
        mod.nameOfPropertyBeingModulated = property;
        mod.amount = amount;
        sound.relationships.modulators.add(mod);
    } catch (e) {
        log("No pude agregar random de " + property + " (agregalo a mano si querés): " + e);
    }
}

// Loop de música: región de loop en la línea de tiempo (lo que se ve como la barra azul arriba del timeline)
// y además el instrumento en modo loop. Si alguna de las dos no la soporta tu versión, la otra alcanza.
function hasLoopRegion(ev) {
    try {
        var markers = ev.timeline.relationships.markers.destinations;
        for (var i = 0; i < markers.length; i++)
            if (markers[i].entity === "LoopRegion") return true;
    } catch (e) { }
    return false;
}

function makeLoop(ev, sound, length, path) {
    if (hasLoopRegion(ev)) return; // ya tiene loop: no lo duplico
    var ok = false;
    try {
        var region = studio.project.create("LoopRegion");
        region.position = 0;
        region.length = length;
        region.timeline = ev.timeline;
        ok = true;
    } catch (e) { log("No pude crear la región de loop en " + path + ": " + e); }
    if (sound) {
        try { sound.looping = true; ok = true; } catch (e2) { }
    }
    if (!ok) log("Activá el loop a mano en " + path + " (clic derecho en el instrumento -> Loop Instrument)");
}

// borra un evento y los audios que usaba (para reemplazarlos por archivos nuevos con el mismo nombre)
function deleteEventAndAudio(ev, path) {
    var files = [];
    try {
        var tracks = ev.groupTracks || [];
        for (var t = 0; t < tracks.length; t++) {
            var mods = tracks[t].modules || [];
            for (var m = 0; m < mods.length; m++) {
                var mod = mods[m];
                if (mod.audioFile) files.push(mod.audioFile);
                var subs = mod.sounds || [];
                for (var k = 0; k < subs.length; k++)
                    if (subs[k].audioFile) files.push(subs[k].audioFile);
            }
        }
    } catch (e) { log("No pude leer los audios de " + path + ": " + e); }

    try { studio.project.deleteObject(ev); log("Evento viejo borrado: " + path); }
    catch (e2) { log("No pude borrar " + path + " (borralo a mano y corré el script de nuevo): " + e2); return; }

    for (var i = 0; i < files.length; i++) {
        try { studio.project.deleteObject(files[i]); }
        catch (e3) { log("No pude borrar un audio viejo de " + path + " (borralo a mano en Assets): " + e3); }
    }
}

function makeEvent(def) {
    var path = "event:/" + def.folder + "/" + def.name;
    var existing = studio.project.lookup(path);
    if (existing && def.replace) {
        deleteEventAndAudio(existing, path);
        existing = null;
    }
    if (existing) {
        // si ya existe y es música, solo me aseguro de que loopee
        if (def.loop) {
            var tracks = existing.groupTracks;
            var snd = (tracks && tracks.length && tracks[0].modules && tracks[0].modules.length) ? tracks[0].modules[0] : null;
            var len = snd && snd.length ? snd.length : 60;
            makeLoop(existing, snd, len, path);
        }
        log("Ya existe: " + path);
        return;
    }

    var folder = getFolder(def.folder);
    var ev = studio.project.create("Event");
    ev.name = def.name;
    ev.folder = folder;

    // importar audios y calcular el largo de la pista
    var assets = [];
    var length = 1;
    for (var i = 0; i < def.files.length; i++) {
        var file = def.files[i];
        var full = (file.indexOf(":/") > 0) ? file : BASE + file; // ruta absoluta o relativa a AudioBotes
        var asset = studio.project.importAudioFile(full);
        if (!asset) { log("No encontré el archivo: " + def.files[i]); continue; }
        assets.push(asset);
        if (asset.length && asset.length > length) length = asset.length;
    }
    if (assets.length === 0) { log("Sin audios para " + path); return; }

    var track = ev.addGroupTrack("Audio");
    var sound;
    if (assets.length === 1) {
        sound = track.addSound(ev.timeline, "SingleSound", 0, length);
        sound.audioFile = assets[0];
    } else {
        // Multi Instrument: elige uno al azar cada vez que suena
        sound = track.addSound(ev.timeline, "MultiSound", 0, length);
        for (var j = 0; j < assets.length; j++) {
            var single = studio.project.create("SingleSound");
            single.audioFile = assets[j];
            sound.relationships.sounds.add(single);
        }
    }

    addRandomizer(sound, "pitch", def.pitch);
    addRandomizer(sound, "volume", def.volume);

    if (def.loop) makeLoop(ev, sound, length, path);

    var bank = studio.project.lookup("bank:/Master");
    if (bank) ev.relationships.banks.add(bank);
    else log("No encontré el banco Master: asigná " + path + " a un banco a mano");

    log("Evento creado: " + path);
}

studio.menu.addMenuItem({
    name: "BoatGame\\Crear eventos",
    execute: function () {
        for (var i = 0; i < EVENTS.length; i++) {
            try { makeEvent(EVENTS[i]); }
            catch (e) { log("Error creando " + EVENTS[i].name + ": " + e); }
        }
        studio.project.save();
        studio.project.build();
        log("Listo: proyecto guardado y compilado.");
    }
});
