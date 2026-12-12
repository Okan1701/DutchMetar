import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { TafForecastType } from '../../../../../../../../shared/enums/taf-forecast-type';
import { AirportForecastCeiling } from '../../../../../../../../shared/models/airport/airport-forecast-ceiling';
import { AirportForecastDetail } from '../../../../../../../../shared/models/airport/airport-forecast-detail';
import { CeilingtypePipe } from '../../../../../../../../shared/pipes/ceilingtype-pipe';
import { HeadingPipe } from '../../../../../../../../shared/pipes/heading-pipe';

type TafLineSection =
    | { type: 'wind'; direction: number; speed: number }
    | { type: 'visibility'; meters: number }
    | { type: 'cloud'; text: string }
    | { type: 'ceilings'; ceilings: AirportForecastCeiling[] }
    | { type: 'weather'; tokens: string };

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

    protected sections = computed((): TafLineSection[] => {
        let taf = this.taf();
        let sections: TafLineSection[] = [];

        if (taf.windDirection != null && taf.windSpeedKnots != null) {
            sections.push({
                type: 'wind',
                direction: taf.windDirection,
                speed: taf.windSpeedKnots,
            });
        }

        if (taf.visibilityMeters != null) {
            sections.push({ type: 'visibility', meters: taf.visibilityMeters });
        }

        if (taf.isCavok) {
            sections.push({ type: 'cloud', text: 'CAVOK' });
        } else if (taf.ceilings.length > 0) {
            sections.push({
                type: 'ceilings',
                ceilings: [...taf.ceilings].sort((x, y) => x.type - y.type),
            });
        } else if (taf.noCloudsDetected) {
            sections.push({ type: 'cloud', text: 'No clouds detected' });
        }

        if (taf.weatherTokens) {
            sections.push({ type: 'weather', tokens: taf.weatherTokens });
        }

        return sections;
    });
}
