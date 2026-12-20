import { copyFileSync, mkdirSync, readdirSync } from 'node:fs';

// Metro emits Fontsource CSS with its original relative font URLs.
const destination = 'dist/_expo/static/css/files';
mkdirSync(destination, { recursive: true });
for (const family of ['@fontsource-variable/geist', '@fontsource/ibm-plex-mono']) {
  const root = 'node_modules/' + family;
  const name = family.split('/')[1];
  copyFileSync(root + '/LICENSE', destination + '/' + name + '-LICENSE.txt');
  for (const file of readdirSync(root + '/files')) {
    if (file.endsWith('-wght-normal.woff2') || file.startsWith('ibm-plex-mono-latin-400-normal.')) {
      copyFileSync(root + '/files/' + file, destination + '/' + file);
    }
  }
}
