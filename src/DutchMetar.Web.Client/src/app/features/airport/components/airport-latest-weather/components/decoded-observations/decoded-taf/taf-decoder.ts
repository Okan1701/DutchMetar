import { AirportForecast } from '../../../../../../../shared/models/airport/airport-forecast';
import { DecodedTafLine } from './decoded-taf-line';

const TAF_HEADER_REGEX =
    /^(?:TAF\s+)?(?:(?:AMD|COR)\s+)?[A-Z]{4}\s+\d{6}Z\s+(\d{2})(\d{2})\/(\d{2})(\d{2})(?:\s|$)/;
const TAF_END_REGEX = /\s*=$/;
// A PROB group is kept together with the TEMPO/BECMG group that follows it.
const LINE_SEPARATOR_REGEX =
    /(?<!PROB(?:30|40)\s*)\s+(?=(?:BECMG|TEMPO|PROB(?:30|40)|FM\d{6})(?:\s|$))/;
const WHITESPACE_REGEX = /\s+/g;
const FM_LINE_REGEX = /^FM\d{6}/;
const PROBABILITY_REGEX = /^PROB(30|40)$/;
const FM_GROUP_REGEX = /^FM(\d{2})(\d{2})(\d{2})$/;
const PERIOD_GROUP_REGEX = /^(\d{2})(\d{2})\/(\d{2})(\d{2})$/;
const WIND_GROUP_REGEX = /^(\d{3}|VRB)P?(\d{2,3})(?:GP?\d{2,3})?KT$/;
const VISIBILITY_GROUP_REGEX = /^\d{4}$/;
const CLOUD_GROUP_REGEX = /^(FEW|SCT|BKN|OVC)(\d{3}|\/{3})(?:CB|TCU|\/{3})?$/;

export type TafValidityWindow = { start: Date; end: Date };

export function decodeTafValidityWindow(
    forecast: AirportForecast | undefined,
): TafValidityWindow | undefined {
    if (!forecast?.issuedAt) return undefined;

    const issuedAt = new Date(forecast.issuedAt);
    if (isNaN(issuedAt.valueOf())) return undefined;

    const match = forecast.rawTaf.trim().match(TAF_HEADER_REGEX);
    if (!match) return undefined;

    const start = resolveValidityDate(Number(match[1]), Number(match[2]), issuedAt);
    if (!start) return undefined;

    const end = resolveValidityDate(Number(match[3]), Number(match[4]), start);
    if (!end || end <= start) return undefined;

    return { start, end };
}

/** The first line is the general forecast; the remaining lines are change groups. */
export function decodeTafLines(forecast: AirportForecast | undefined): DecodedTafLine[] {
    const rawLines =
        forecast?.rawTaf
            .trim()
            .replace(TAF_END_REGEX, '')
            .split(LINE_SEPARATOR_REGEX)
            .map((line) => line.replace(WHITESPACE_REGEX, ' ')) ?? [];
    const validity = decodeTafValidityWindow(forecast);

    const lines = rawLines.map((rawText, index): DecodedTafLine => {
        const line =
            index === 0
                ? { rawText, from: validity?.start, to: validity?.end }
                : decodeChangeLine(rawText, validity);
        return {
            ...line,
            ...decodeWind(rawText),
            ...decodeVisibility(rawText),
            ...decodeCeilings(rawText),
        };
    });

    // An FM group lasts until the next FM group or the end of the validity window.
    const fromLines = lines.filter((line) => FM_LINE_REGEX.test(line.rawText));
    for (let index = 0; index < fromLines.length - 1; index++) {
        const line = fromLines[index];
        const nextStart = fromLines[index + 1].from;
        if (line.from && nextStart && nextStart > line.from) line.to = nextStart;
    }
    return lines;
}

function decodeChangeLine(
    rawText: string,
    validity: TafValidityWindow | undefined,
): DecodedTafLine {
    const line: DecodedTafLine = { rawText };
    const tokens = rawText.split(' ');

    const probability = tokens[0].match(PROBABILITY_REGEX);
    if (probability) {
        line.probability = Number(probability[1]);
        tokens.shift();
    }
    if (tokens[0] === 'BECMG' || tokens[0] === 'TEMPO') {
        line.trend = tokens.shift();
    }
    if (!validity) return line;

    const from = tokens[0]?.match(FM_GROUP_REGEX);
    if (from) {
        const start = resolveValidityDate(Number(from[1]), Number(from[2]), validity.start);
        const minute = Number(from[3]);
        if (start && minute < 60) {
            start.setUTCMinutes(minute);
            if (start >= validity.start && start < validity.end) {
                line.from = start;
                line.to = validity.end;
            }
        }
        return line;
    }

    const period = tokens[0]?.match(PERIOD_GROUP_REGEX);
    if (period) {
        const start = resolveValidityDate(Number(period[1]), Number(period[2]), validity.start);
        const end = start && resolveValidityDate(Number(period[3]), Number(period[4]), start);
        if (start && end && start >= validity.start && end <= validity.end && end > start) {
            line.from = start;
            line.to = end;
        }
    }
    return line;
}

function decodeWind(rawText: string): Pick<DecodedTafLine, 'windDirection' | 'windSpeed'> {
    for (const token of rawText.split(' ')) {
        const wind = token.match(WIND_GROUP_REGEX);
        if (wind) {
            return {
                windDirection: wind[1] === 'VRB' ? undefined : Number(wind[1]),
                windSpeed: Number(wind[2]),
            };
        }
    }
    return {};
}

function decodeVisibility(rawText: string): Pick<DecodedTafLine, 'visibility'> {
    for (const token of rawText.split(' ')) {
        // CAVOK implies at least 10 km, which is reported as 9999 in the raw TAF.
        if (token === 'CAVOK') return { visibility: 9999 };
        if (VISIBILITY_GROUP_REGEX.test(token)) return { visibility: Number(token) };
    }
    return {};
}

function decodeCeilings(rawText: string): Pick<DecodedTafLine, 'ceilings'> {
    const ceilings = rawText
        .split(' ')
        .map((token) => token.match(CLOUD_GROUP_REGEX))
        .filter((cloud) => cloud !== null)
        .map((cloud) => ({
            type: cloud[1],
            altitude: cloud[2] === '///' ? undefined : Number(cloud[2]) * 100,
        }));
    return ceilings.length > 0 ? { ceilings } : {};
}

function resolveValidityDate(day: number, hour: number, reference: Date): Date | undefined {
    if (day < 1 || day > 31 || hour > 24) return undefined;

    // TAF validity groups omit the month; use the nearby reference date to resolve rollover.
    let month = reference.getUTCMonth();
    if (day - reference.getUTCDate() > 15) month--;
    else if (reference.getUTCDate() - day > 15) month++;

    const date = new Date(Date.UTC(reference.getUTCFullYear(), month, day));
    if (date.getUTCDate() !== day) return undefined;

    date.setUTCHours(hour);
    return date;
}
