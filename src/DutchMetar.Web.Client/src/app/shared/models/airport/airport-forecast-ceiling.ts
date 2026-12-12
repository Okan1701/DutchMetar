import { CeilingType } from '../../enums/ceiling-type';

export type AirportForecastCeiling = {
    type: CeilingType;
    height: number;
    isCumulonimbus: boolean;
}
