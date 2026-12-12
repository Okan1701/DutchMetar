import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { TafForecastType } from '../../../../../../../../shared/enums/taf-forecast-type';
import { AirportForecastDetail } from '../../../../../../../../shared/models/airport/airport-forecast-detail';
import { CeilingtypePipe } from '../../../../../../../../shared/pipes/ceilingtype-pipe';
import { HeadingPipe } from '../../../../../../../../shared/pipes/heading-pipe';

@Component({
    imports: [DatePipe, DecimalPipe, CeilingtypePipe, HeadingPipe],
    selector: 'app-decoded-taf-line',
    styleUrl: './decoded-taf-line.scss',
    templateUrl: './decoded-taf-line.html',
})
export class DecodedTafLine {
    public taf = input.required<AirportForecastDetail>();

    protected trend = computed(() => {
        switch (this.taf().forecastType) {
            case TafForecastType.Tempo:
                return 'TEMPO';
            case TafForecastType.Becoming:
                return 'BECMG';
            case TafForecastType.From:
                return 'FM';
            default:
                return undefined;
        }
    });

    protected hasBadge = computed(
        () =>
            this.taf().probabilityPercent != null ||
            this.trend() !== undefined ||
            this.taf().validFrom != null ||
            this.taf().validTo != null,
    );

    protected hasWind = computed(
        () => this.taf().windDirection != null && this.taf().windSpeedKnots != null,
    );

    protected hasVisibility = computed(() => this.taf().visibilityMeters != null);

    protected sortedCeilings = computed(() =>
        [...this.taf().ceilings].sort((x, y) => x.type - y.type),
    );

    protected hasClouds = computed(
        () =>
            this.taf().isCavok ||
            this.sortedCeilings().length > 0 ||
            this.taf().noCloudsDetected,
    );

    protected hasWeather = computed(() => !!this.taf().weatherTokens);
}
