import { DecodedTafLineCeiling } from './decoded-taf-line-ceiling';

export type DecodedTafLine = {
    rawText: string;
    from?: Date;
    to?: Date;
    probability?: number;
    trend?: string;
    windDirection?: number;
    windSpeed?: number;
    ceilings?: DecodedTafLineCeiling[];
    visibility?: number;
};
