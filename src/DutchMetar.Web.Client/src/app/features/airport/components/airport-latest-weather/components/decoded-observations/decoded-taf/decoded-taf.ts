import { Component, input } from '@angular/core';
import { AirportDetails } from '../../../../../../../shared/models/airport/airport-details';
import { DatePipe, JsonPipe } from '@angular/common';
import { AirportForecastDetail } from '../../../../../../../shared/models/airport/airport-forecast-detail';
import { DecodedTafLine } from './decoded-taf-line/decoded-taf-line';
import { MatIcon } from '@angular/material/icon';

@Component({
    imports: [DatePipe, JsonPipe, DecodedTafLine, MatIcon],
    selector: 'app-decoded-taf',
    styleUrl: './decoded-taf.scss',
    templateUrl: './decoded-taf.html',
})
export class DecodedTaf {
    public airportDetails = input.required<AirportDetails>();

    protected get forecastHeader(): AirportForecastDetail | undefined {
        let headers = this.airportDetails().latestForecast?.forecasts.filter(
            (x) => x.isHeaderSegment,
        );
        return headers && headers?.length > 0 ? headers[0] : undefined;
    }

    protected get forecastChanges(): AirportForecastDetail[] {
        return (
            this.airportDetails()?.latestForecast?.forecasts.filter((x) => !x.isHeaderSegment) ?? []
        );
    }
}
