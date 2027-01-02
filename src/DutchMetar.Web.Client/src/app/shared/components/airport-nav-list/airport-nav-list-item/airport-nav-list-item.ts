import { Component, input } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { MatIconModule } from '@angular/material/icon';
import { MatRippleModule } from '@angular/material/core';
import { RouterLink } from '@angular/router';
import { AirportSummary } from '../../../models/airport/airport-summary';
import { AirportMetarCeiling } from '../../../models/airport/airport-metar-ceiling';
import { MeteoCondition } from '../../../types/meteo-condition';
import { Badge } from '../../badge/badge';
import { HeadingPipe } from '../../../pipes/heading-pipe';
import { MatTooltipModule } from '@angular/material/tooltip';
import { CeilingtypePipe } from '../../../pipes/ceilingtype-pipe';

@Component({
    selector: 'app-airport-nav-list-item',
    imports: [DatePipe, DecimalPipe, MatIconModule, MatRippleModule, RouterLink, Badge, HeadingPipe, MatTooltipModule, CeilingtypePipe],
    templateUrl: './airport-nav-list-item.html',
    styleUrl: './airport-nav-list-item.scss',
})
export class AirportNavListItem {
    public airport = input.required<AirportSummary>();
    public active = input<boolean>(false);

    protected readonly MeteoCondition = MeteoCondition;

    protected getLowestCeiling(ceilings: AirportMetarCeiling[] | undefined): AirportMetarCeiling | undefined {
        return ceilings?.reduce<AirportMetarCeiling | undefined>(
            (lowest, ceiling) => !lowest || ceiling.height < lowest.height ? ceiling : lowest,
            undefined,
        );
    }
}
