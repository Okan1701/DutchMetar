import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { BehaviorSubject, Subject } from 'rxjs';
import { AirportNavList } from './airport-nav-list';
import { AirportService } from '../../services/airport-service';
import { AirportSummary } from '../../models/airport/airport-summary';
import { KNMI_SOURCE } from '../../constants/airport-source';
import { MeteoCondition } from '../../types/meteo-condition';

describe('AirportNavList', () => {
    let fixture: ComponentFixture<AirportNavList>;
    let airports: BehaviorSubject<AirportSummary[]>;
    let currentAirport: Subject<AirportSummary>;
    const schiphol: AirportSummary = {
        icao: 'EHAM',
        source: KNMI_SOURCE,
        hasHistory: true,
        meteoCondition: MeteoCondition.Vmc,
        lastUpdated: new Date(),
    };
    const rotterdam: AirportSummary = { ...schiphol, icao: 'EHRD' };
    const externalAirport: AirportSummary = {
        ...schiphol,
        icao: 'EHDL',
        source: 'AviationWeather.gov',
        hasHistory: false,
    };
    const futureSourceAirport: AirportSummary = {
        ...externalAirport,
        icao: 'EHEH',
        source: 'FutureWeatherSource',
    };

    function rows(): HTMLElement[] {
        return Array.from(fixture.nativeElement.querySelectorAll('.airport-item'));
    }

    function activeIcaos(): string[] {
        return rows()
            .filter((row) => row.classList.contains('active'))
            .map((row) => row.querySelector('.title')!.textContent!.trim());
    }

    function search(value: string): void {
        const input: HTMLInputElement = fixture.nativeElement.querySelector('input');
        input.value = value;
        input.dispatchEvent(new Event('input'));
        fixture.detectChanges();
    }

    beforeEach(async () => {
        airports = new BehaviorSubject([externalAirport, rotterdam, schiphol, futureSourceAirport]);
        currentAirport = new Subject<AirportSummary>();
        const service: Pick<AirportService, 'airports$' | 'currentAirport$'> = {
            airports$: airports.asObservable(),
            currentAirport$: currentAirport.asObservable(),
        };
        await TestBed.configureTestingModule({
            imports: [AirportNavList],
            providers: [provideRouter([]), { provide: AirportService, useValue: service }],
        }).compileComponents();
        fixture = TestBed.createComponent(AirportNavList);
        fixture.detectChanges();
        await fixture.whenStable();
    });

    it('groups KNMI airports before other stations and opens both groups by default', () => {
        const sections: HTMLElement[] = Array.from(fixture.nativeElement.querySelectorAll('mat-expansion-panel'));

        expect(sections).toHaveLength(2);
        expect(sections.every((section) => section.classList.contains('mat-expanded'))).toBe(true);
        expect(
            Array.from(sections[0].querySelectorAll('.airport-item')).map((row) =>
                row.querySelector('.title')!.textContent!.trim(),
            ),
        ).toEqual(['EHRD', 'EHAM']);
        expect(
            Array.from(sections[1].querySelectorAll('.airport-item')).map((row) =>
                row.querySelector('.title')!.textContent!.trim(),
            ),
        ).toEqual(['EHDL', 'EHEH']);
        expect(activeIcaos()).toEqual([]);
    });

    it('allows each airport section to be collapsed', async () => {
        const sections: HTMLElement[] = Array.from(fixture.nativeElement.querySelectorAll('mat-expansion-panel'));

        sections[0].querySelector('mat-expansion-panel-header')!.dispatchEvent(new MouseEvent('click'));
        fixture.detectChanges();
        await fixture.whenStable();

        expect(sections[0].classList.contains('mat-expanded')).toBe(false);
        expect(sections[1].classList.contains('mat-expanded')).toBe(true);
    });

    it('uses case-insensitive service selection across route and airport refreshes', async () => {
        TestBed.inject(Router).resetConfig([
            { path: 'airport/:icao', children: [] },
            { path: 'history/:icao', children: [] },
        ]);
        await TestBed.inject(Router).navigateByUrl('/airport/EHAM');
        currentAirport.next({ ...rotterdam, icao: 'ehrd' });
        fixture.detectChanges();
        expect(activeIcaos()).toEqual(['EHRD']);

        airports.next([{ ...schiphol }, { ...rotterdam }]);
        fixture.detectChanges();
        expect(activeIcaos()).toEqual(['EHRD']);

        await TestBed.inject(Router).navigateByUrl('/history/EHAM');
        fixture.detectChanges();
        expect(activeIcaos()).toEqual(['EHRD']);
    });

    it('filters case-insensitively and reflects selection changes while filtered', () => {
        currentAirport.next(schiphol);
        fixture.detectChanges();
        search('ehrd');
        expect(rows()).toHaveLength(1);
        expect(rows()[0].textContent).toContain('EHRD');
        expect(activeIcaos()).toEqual([]);

        search('EHXX');
        expect(rows()).toHaveLength(0);
        currentAirport.next(rotterdam);
        fixture.detectChanges();

        search('');
        expect(rows()).toHaveLength(4);
        expect(activeIcaos()).toEqual(['EHRD']);
    });
});
