import { AirportForecastDetail } from './airport-forecast-detail';

export type AirportForecast = {
    rawTaf: string;
    issuedAt?: string;
    validFrom?: string;
    validTo?: string;
    isAmended: boolean;
    isCorrected: boolean;
    isNil: boolean;
    forecasts: AirportForecastDetail[];
}