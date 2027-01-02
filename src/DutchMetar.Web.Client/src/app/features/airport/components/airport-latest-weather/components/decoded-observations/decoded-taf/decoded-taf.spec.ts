import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Clipboard } from '@angular/cdk/clipboard';
import { MatSnackBar } from '@angular/material/snack-bar';
import { TafForecastType } from '../../../../../../../shared/enums/taf-forecast-type';
import { AirportDetails } from '../../../../../../../shared/models/airport/airport-details';
import { AirportForecastDetail } from '../../../../../../../shared/models/airport/airport-forecast-detail';
import { DecodedTaf } from './decoded-taf';
import { MeteoCondition } from '../../../../../../../shared/types/meteo-condition';

describe('DecodedTaf', () => {
    let component: DecodedTaf;
    let fixture: ComponentFixture<DecodedTaf>;
    let element: HTMLElement;

    function createForecastDetail(
        isHeaderSegment: boolean,
        overrides: Partial<AirportForecastDetail> = {},
    ): AirportForecastDetail {
        return {
            isHeaderSegment,
            forecastType: TafForecastType.None,
            isCavok: true,
            noCloudsDetected: false,
            ceilings: [],
            ...overrides,
        };
    }

    function createAirportDetails(
        forecasts: AirportForecastDetail[] = [],
    ): AirportDetails {
        return {
            icao: 'EHAM',
            meteoCondition: MeteoCondition.None,
            lastUpdated: new Date(),
            latestForecast: {
                rawTaf: 'TAF EHAM',
                validFrom: '2026-12-12T12:00:00Z',
                validTo: '2026-12-13T12:00:00Z',
                isAmended: false,
                isCorrected: false,
                isNil: false,
                forecasts,
            },
        };
    }

    beforeEach(async () => {
        await TestBed.configureTestingModule({
            imports: [DecodedTaf],
            providers: [
                { provide: Clipboard, useValue: { copy: vi.fn().mockReturnValue(true) } },
                { provide: MatSnackBar, useValue: { open: vi.fn() } },
            ],
        }).compileComponents();

        fixture = TestBed.createComponent(DecodedTaf);
        component = fixture.componentInstance;
        element = fixture.nativeElement;
        fixture.componentRef.setInput('airportDetails', createAirportDetails());
        fixture.detectChanges();
    });

    it('should create', () => {
        expect(component).toBeTruthy();
    });

    it('renders the overall forecast validity period in UTC', () => {
        fixture.componentRef.setInput(
            'airportDetails',
            createAirportDetails([createForecastDetail(true)]),
        );
        fixture.detectChanges();

        expect(element.querySelectorAll('.header')[1]?.textContent?.replace(/\s+/g, ' ').trim()).toBe(
            'Valid from 12/12 12:00z to 13/12 12:00z.',
        );
    });

    it('renders the initial forecast followed by each forecast change', () => {
        fixture.componentRef.setInput(
            'airportDetails',
            createAirportDetails([
                createForecastDetail(true),
                createForecastDetail(false, {
                    forecastType: TafForecastType.Tempo,
                    isCavok: false,
                }),
                createForecastDetail(false, {
                    forecastType: TafForecastType.Becoming,
                    isCavok: false,
                }),
            ]),
        );
        fixture.detectChanges();

        let lines = Array.from(element.querySelectorAll('app-decoded-taf-line'));
        expect(lines).toHaveLength(3);
        expect(lines.map((line) => line.textContent?.replace(/\s+/g, ' ').trim())).toEqual([
            'CAVOK',
            'TEMPO',
            'BECMG',
        ]);
        expect(
            Array.from(element.querySelectorAll('.header')).some((header) =>
                header.textContent?.includes('Forecast changes'),
            ),
        ).toBe(true);
    });

    it('shows the empty-header message while still rendering forecast changes', () => {
        fixture.componentRef.setInput(
            'airportDetails',
            createAirportDetails([createForecastDetail(false, { forecastType: TafForecastType.Tempo })]),
        );
        fixture.detectChanges();

        expect(element.textContent).toContain('No initial forecast available');
        expect(element.querySelectorAll('app-decoded-taf-line')).toHaveLength(1);
        expect(element.querySelector('.decoded-changes-container')?.textContent).toContain('TEMPO');
    });

    it('does not render the forecast changes section when there are no change groups', () => {
        fixture.componentRef.setInput(
            'airportDetails',
            createAirportDetails([createForecastDetail(true)]),
        );
        fixture.detectChanges();

        expect(element.querySelector('.decoded-changes-container')).toBeNull();
        expect(element.querySelectorAll('app-decoded-taf-line')).toHaveLength(1);
    });
});
