import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);

const repoRoot = path.resolve(__dirname, '..', '..');
const viPath = path.join(repoRoot, 'src', 'BookingHotel.Domain.Shared', 'Localization', 'BookingHotel', 'vi.json');
const enPath = path.join(repoRoot, 'src', 'BookingHotel.Domain.Shared', 'Localization', 'BookingHotel', 'en.json');
const outPath = path.join(repoRoot, 'angular', 'src', 'app', 'shared', 'localization', 'fallback-localizations.ts');

const viJson = JSON.parse(fs.readFileSync(viPath, 'utf8'));
const enJson = JSON.parse(fs.readFileSync(enPath, 'utf8'));

const viTexts = viJson.Texts ?? viJson.texts ?? {};
const enTexts = enJson.Texts ?? enJson.texts ?? {};

const sortedRecord = (obj) => {
  const out = {};
  for (const key of Object.keys(obj).sort((a, b) => a.localeCompare(b))) {
    out[key] = obj[key];
  }
  return out;
};

const content = `// AUTO-GENERATED from src/BookingHotel.Domain.Shared/Localization/BookingHotel/{vi,en}.json
// Run \`npm run sync:i18n\` inside BookingHotel/angular to regenerate. Do not edit manually.

export const FALLBACK_VI: Record<string, string> = ${JSON.stringify(sortedRecord(viTexts), null, 2)};

export const FALLBACK_EN: Record<string, string> = ${JSON.stringify(sortedRecord(enTexts), null, 2)};
`;

fs.writeFileSync(outPath, content, 'utf8');
console.log(`Synced fallback-localizations.ts (${Object.keys(viTexts).length} VI keys, ${Object.keys(enTexts).length} EN keys).`);
