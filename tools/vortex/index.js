// Vortex game extension for UnderRail with UnderRailWorks (untested in Vortex: written to its documented game-extension
// API, see README.md). What it does:
//  - finds UnderRail (Steam 250520);
//  - a Works mod (an archive with a mod.json) goes to <game>\Mods\<id>\ (the folder that holds mod.json);
//  - UnderRailWorks itself (an archive with UnderRailWorks.dll) goes to the game folder; then run the patcher
//    (the "UnderRailWorks patcher" tool) once, and again after a game update.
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

function installWorksMod(files, destinationPath) {
  const manifest = files.find(f => path.basename(f).toLowerCase() === 'mod.json');
  const root = path.dirname(manifest);
  return fs.readFileAsync(path.join(destinationPath, manifest), { encoding: 'utf8' })
    .then(text => { try { return JSON.parse(text.replace(/^﻿/, '')).id; } catch (e) { return undefined; } })
    .then(id => {
      const name = id || (root === '.' ? path.basename(destinationPath, '.installing') : path.basename(root));
      const instructions = files
        .filter(f => !f.endsWith(path.sep) && (root === '.' || f.startsWith(root + path.sep)))
        .map(f => ({ type: 'copy', source: f, destination: path.join('Mods', name, root === '.' ? f : path.relative(root, f)) }));
      return { instructions };
    });
}

// --- UnderRailWorks itself: everything into the game folder ------------------------------------------------------
function testWorks(files, gameId) {
  return Promise.resolve({ supported: gameId === GAME_ID && files.some(f => path.basename(f).toLowerCase() === 'underrailworks.dll'), requiredFiles: [] });
}

function installWorks(files) {
  const dll = files.find(f => path.basename(f).toLowerCase() === 'underrailworks.dll');
  const root = path.dirname(dll);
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
      { id: 'underrailworks-patcher', name: 'UnderRailWorks patcher', executable: () => 'UnderRailWorks-Patcher.exe', requiredFiles: ['UnderRailWorks-Patcher.exe'], relative: true, exclusive: true },
    ],
  });
  context.registerInstaller('underrailworks-framework', 20, testWorks, installWorks);
  context.registerInstaller('underrailworks-mod', 25, testWorksMod, installWorksMod);
  return true;
}

module.exports = { default: main };
