import { AirportSummary } from './airport-summary';

export type AirportsResult = {
    requestId: string;
    airports: AirportSummary[];
};