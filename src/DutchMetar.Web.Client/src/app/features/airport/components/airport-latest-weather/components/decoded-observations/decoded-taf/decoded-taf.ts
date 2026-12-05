import { Component, computed, input } from '@angular/core';
import { DatePipe } from '@angular/common';
import { AirportDetails } from '../../../../../../../shared/models/airport/airport-details';
import { decodeTafLines, decodeTafValidityWindow } from './taf-decoder';
import { HeadingPipe } from '../../../../../../../shared/pipes/heading-pipe';

@Component({
    imports: [DatePipe, HeadingPipe],
    selector: 'app-decoded-taf',
    styleUrl: './decoded-taf.scss',
    templateUrl: './decoded-taf.html',
})
export class DecodedTaf {
    public airportDetails = input.required<AirportDetails>();

    protected validityWindow = computed(() =>
        decodeTafValidityWindow(this.airportDetails().latestForecast),
    );

    private forecastLines = computed(() => decodeTafLines(this.airportDetails().latestForecast));

    protected generalForecastLine = computed(() => this.forecastLines().at(0));

    protected changeForecastLines = computed(() => this.forecastLines().slice(1));
}
