import { TafForecastType } from '../../enums/taf-forecast-type';
import { AirportForecastCeiling } from './airport-forecast-ceiling';

export type AirportForecastDetail = {
    isHeaderSegment: boolean;
    forecastType: TafForecastType;
    probabilityPercent?: number | null;
    validFrom?: string;
    validTo?: string;
    isCavok: boolean;
    noCloudsDetected: boolean;
    windDirection?: number;
    windSpeedKnots?: number;
    windSpeedGustsKnots?: number;
    visibilityMeters?: number;
    weatherTokens?: string;
    ceilings: AirportForecastCeiling[];
}
