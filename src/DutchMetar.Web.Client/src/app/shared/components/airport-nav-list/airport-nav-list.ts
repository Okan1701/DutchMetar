import { Component, output } from '@angular/core';
import { AirportService } from '../../services/airport-service';
import { BehaviorSubject, combineLatestWith, map, Observable, shareReplay, startWith } from 'rxjs';
import { CommonModule } from '@angular/common';
import { AirportSummary } from '../../models/airport/airport-summary';
import { KNMI_SOURCE } from '../../constants/airport-source';
import { MatIconModule } from '@angular/material/icon';
import { MatExpansionModule } from '@angular/material/expansion';
import { MatFormField, MatInput, MatLabel, MatSuffix } from '@angular/material/input';
import { AirportNavListItem } from './airport-nav-list-item/airport-nav-list-item';
import { MatTooltip } from '@angular/material/tooltip';
import { Badge } from '../badge/badge';

type AirportNavItem = { airport: AirportSummary; active: boolean };

@Component({
    selector: 'app-airport-nav-list',
    imports: [
    CommonModule,
    MatIconModule,
    MatExpansionModule,
    MatFormField,
    MatInput,
    MatLabel,
    MatSuffix,
    AirportNavListItem,
    MatTooltip,
    Badge
],
    templateUrl: './airport-nav-list.html',
    styleUrl: './airport-nav-list.scss',
})
export class AirportNavList {
    public readonly airportSelected = output<void>();
    protected readonly featuresAirportItems$: Observable<AirportNavItem[]>;
    protected readonly otherAirportItems$: Observable<AirportNavItem[]>;

    private readonly searchValue$ = new BehaviorSubject<string>('');

    constructor(airportService: AirportService) {
        const airportItems$ = airportService.airports$.pipe(
            combineLatestWith(this.searchValue$),
            map(([airports, searchValue]) =>
                searchValue
                    ? airports.filter((x) =>
                          x.icao.toLocaleLowerCase().includes(searchValue.toLowerCase()),
                      )
                    : airports,
            ),
            combineLatestWith(airportService.currentAirport$.pipe(startWith(null))),
            map(([airports, currentAirport]) =>
                airports.map((airport) => ({
                    airport,
                    active: currentAirport?.icao
                        ? airport.icao.toUpperCase() === currentAirport.icao.toUpperCase()
                        : false,
                })),
                    ),
        );

        const airportGroups$ = airportItems$.pipe(
            map((items) => {
                const featuredItems = items.filter((item) => item.airport.source === KNMI_SOURCE);
                const featuredIcaos = new Set(
                    featuredItems.map((item) => item.airport.icao.toUpperCase()),
                );

                return {
                    featuredItems,
                    otherItems: items.filter(
                        (item) => !featuredIcaos.has(item.airport.icao.toUpperCase()),
                    ),
                };
            }),
            shareReplay({ bufferSize: 1, refCount: true }),
        );

        this.featuresAirportItems$ = airportGroups$.pipe(map((groups) => groups.featuredItems));
        this.otherAirportItems$ = airportGroups$.pipe(map((groups) => groups.otherItems));
    }

    protected onSearchValueChange(event: Event): void {
        this.searchValue$.next((event.target as HTMLInputElement).value);
    }
}
