// Vortex game extension for UnderRail with UnderRailWorks (untested in Vortex: written to its documented game-extension
// API, see README.md). What it does:
//  - finds UnderRail (Steam 250520);
//  - a Works mod (an archive with a mod.json) goes to <game>\Mods\<id>\ (the folder that holds mod.json; an archive whose mod.json has no valid id is refused, as Works refuses it);
//  - UnderRailWorks itself (an archive with UnderRailWorks/UnderRailWorks.dll) goes to the game folder as it is laid out:
//    the three start files beside underrail.exe and the UnderRailWorks folder. Nothing to run afterwards (the
//    "UnderRailWorks patcher" tool only switches installs older than the start files).
const path = require('path');
const { fs, util } = require('vortex-api');

const GAME_ID = 'underrailexpedition';     // UnderRail's Nexus section (domain underrailexpedition)
const STEAM_ID = '250520';

function findGame() {
  return util.GameStoreHelper.findByAppId([STEAM_ID]).then(game => game.gamePath);
}

function prepare(discovery) {
  return fs.ensureDirWritableAsync(path.join(discovery.path, 'Mods'));
}

// --- Works mods: the folder with mod.json, named by its id --------------------------------------------------------
function testWorksMod(files, gameId) {
  const supported = gameId === GAME_ID && files.some(f => path.basename(f).toLowerCase() === 'mod.json')
    && !files.some(f => path.basename(f).toLowerCase() === 'underrailworks.dll');
  return Promise.resolve({ supported, requiredFiles: [] });
}

// Why id can't be a mod id (the same rules as Works' ModIds.Refused: no folder-name fallback, so a mod keeps its id
// however it was installed), or null.
function idProblem(id) {
  if (typeof id !== 'string' || id === '') return 'it has no id (mod.json "id")';
  if (!/^[A-Za-z0-9_-]+$/.test(id)) return 'its id "' + id + '" may only use ASCII letters, digits, "_" and "-"';
  if (!/^[A-Za-z0-9]/.test(id)) return 'its id "' + id + '" must start with a letter or a digit';
  if (id.length > 64) return 'its id "' + id + '" is longer than 64 characters';
  if (/^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])$/i.test(id)) return 'its id "' + id + '" is a name Windows keeps for a device';
  if (/^UnderRailWorks/i.test(id) || /^(Works|profiles|tokens)$/i.test(id)) return 'its id "' + id + '" is reserved for UnderRailWorks itself';
  return null;
}

function installWorksMod(files, destinationPath) {
  const manifest = files.find(f => path.basename(f).toLowerCase() === 'mod.json');
  const root = path.dirname(manifest);
  return fs.readFileAsync(path.join(destinationPath, manifest), { encoding: 'utf8' })
    .then(text => { try { return JSON.parse(text.replace(/^\uFEFF/, '')).id; } catch (e) { return undefined; } })
    .then(id => {
      const problem = idProblem(id);
      if (problem) return Promise.reject(new Error('This mod can\'t be installed: ' + problem + '. UnderRailWorks refuses it too.'));
      const name = id;
      const instructions = files
        .filter(f => !f.endsWith(path.sep) && (root === '.' || f.startsWith(root + path.sep)))
        .map(f => ({ type: 'copy', source: f, destination: path.join('Mods', name, root === '.' ? f : path.relative(root, f)) }));
      return { instructions };
    });
}

// --- UnderRailWorks itself: the start files and the UnderRailWorks folder into the game folder ------------------
function testWorks(files, gameId) {
  return Promise.resolve({ supported: gameId === GAME_ID && files.some(f => path.basename(f).toLowerCase() === 'underrailworks.dll'), requiredFiles: [] });
}

function installWorks(files) {
  const dll = files.find(f => path.basename(f).toLowerCase() === 'underrailworks.dll');
  // The archive's folder holding UnderRailWorks/ (and the start files): what goes into the game folder.
  const works = path.dirname(dll);
  const root = path.basename(works).toLowerCase() === 'underrailworks' ? path.dirname(works) : works;
  const instructions = files
    .filter(f => !f.endsWith(path.sep) && (root === '.' || f.startsWith(root + path.sep)))
    .map(f => ({ type: 'copy', source: f, destination: root === '.' ? f : path.relative(root, f) }));
  return Promise.resolve({ instructions });
}

function main(context) {
  context.registerGame({
    id: GAME_ID,
    name: 'UnderRail',
    mergeMods: true,
    queryPath: findGame,
    queryModPath: () => '.',
    logo: 'gameart.jpg',
    executable: () => 'underrail.exe',
    requiredFiles: ['underrail.exe'],
    setup: prepare,
    environment: { SteamAPPId: STEAM_ID },
    details: { steamAppId: +STEAM_ID },
    supportedTools: [
      { id: 'underrailworks-patcher', name: 'UnderRailWorks patcher', executable: () => path.join('UnderRailWorks', 'UnderRailWorks-Patcher.exe'), requiredFiles: [path.join('UnderRailWorks', 'UnderRailWorks-Patcher.exe')], relative: true, exclusive: true },
    ],
  });
  context.registerInstaller('underrailworks-framework', 20, testWorks, installWorks);
  context.registerInstaller('underrailworks-mod', 25, testWorksMod, installWorksMod);
  return true;
}

module.exports = { default: main };
