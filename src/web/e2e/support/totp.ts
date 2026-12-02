import { createHmac } from 'node:crypto';

const base32Alphabet = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ234567';
const stepSeconds = 30;
const digits = 6;
const bitsPerCharacter = 5;
const bitsPerByte = 8;
const lowestByteMask = 0xff;
const base32IndexMask = 0x1f;
const positiveInt32Mask = 0x7fffffff;
const counterBytes = 8;
const hmacDigestOffsetMask = 0x0f;

export function decodeBase32(value: string): Buffer {
  const bytes: number[] = [];
  let buffer = 0;
  let bits = 0;

  for (const character of value.replace(/[\s=]/gu, '').toUpperCase()) {
    const index = base32Alphabet.indexOf(character);

    if (index < 0) {
      throw new Error(`"${character}" is not a Base32 character.`);
    }

    buffer = (buffer << bitsPerCharacter) | index;
    bits += bitsPerCharacter;

    if (bits >= bitsPerByte) {
      bits -= bitsPerByte;
      bytes.push((buffer >> bits) & lowestByteMask);
      buffer &= (1 << bits) - 1;
    }
  }

  return Buffer.from(bytes);
}

export function encodeBase32(bytes: Buffer): string {
  let output = '';
  let buffer = 0;
  let bits = 0;

  for (const byte of bytes) {
    buffer = (buffer << bitsPerByte) | byte;
    bits += bitsPerByte;

    while (bits >= bitsPerCharacter) {
      bits -= bitsPerCharacter;
      output += base32Alphabet[(buffer >> bits) & base32IndexMask];
      buffer &= (1 << bits) - 1;
    }
  }

  return bits > 0
    ? output + base32Alphabet[(buffer << (bitsPerCharacter - bits)) & base32IndexMask]
    : output;
}

export function totpCode(base32Key: string, at: Date = new Date()): string {
  const counter = Buffer.alloc(counterBytes);

  counter.writeBigUInt64BE(BigInt(Math.floor(at.getTime() / 1000 / stepSeconds)));

  const hash = createHmac('sha1', decodeBase32(base32Key)).update(counter).digest();
  const offset = (hash.at(-1) ?? 0) & hmacDigestOffsetMask;
  const binary = hash.readUInt32BE(offset) & positiveInt32Mask;

  return (binary % 10 ** digits).toString().padStart(digits, '0');
}

export function wrongTotpCode(base32Key: string, at: Date = new Date(), skip = 0): string {
  const acceptedStepsEachSide = 2;
  const accepted = new Set<string>();

  for (let step = -acceptedStepsEachSide - 1; step <= acceptedStepsEachSide + 1; step += 1) {
    accepted.add(totpCode(base32Key, new Date(at.getTime() + step * stepSeconds * 1000)));
  }

  for (let candidate = skip; candidate < 10 ** digits; candidate += 1) {
    const code = candidate.toString().padStart(digits, '0');

    if (!accepted.has(code)) {
      return code;
    }
  }

  throw new Error('Every six-digit code is accepted.');
}

export class TotpDevice {
  private readonly used = new Set<string>();
  private wrongCodes = 0;

  public constructor(public readonly key: string) {}

  public nextCode(at: Date = new Date()): string {
    const offsets = [0, 1, -1, 2, -2];

    for (const offset of offsets) {
      const code = totpCode(this.key, new Date(at.getTime() + offset * stepSeconds * 1000));

      if (!this.used.has(code)) {
        this.used.add(code);

        return code;
      }
    }

    throw new Error('Every code in the accepted window was already used.');
  }

  public wrongCode(at: Date = new Date()): string {
    const code = wrongTotpCode(this.key, at, this.wrongCodes);

    this.wrongCodes = Number(code) + 1;

    return code;
  }
}
