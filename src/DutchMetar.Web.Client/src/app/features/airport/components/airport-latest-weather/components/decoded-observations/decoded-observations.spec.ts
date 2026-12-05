import { ComponentFixture, TestBed } from '@angular/core/testing';
import { AirportCurrentMetar } from '../../../../../../shared/models/airport/airport-current-metar';
import { CeilingType } from '../../../../../../shared/enums/ceiling-type';
import { MeteoCondition } from '../../../../../../shared/types/meteo-condition';
import { DecodedObservations } from './decoded-observations';

describe('DecodedObservations', () => {
    let component: DecodedObservations;
    let fixture: ComponentFixture<DecodedObservations>;

    beforeEach(async () => {
        await TestBed.configureTestingModule({
            imports: [DecodedObservations],
        }).compileComponents();

        fixture = TestBed.createComponent(DecodedObservations);
        component = fixture.componentInstance;
        fixture.componentRef.setInput('airportDetails', {
            icao: 'EHAM',
            meteoCondition: MeteoCondition.None,
            lastUpdated: new Date(),
        });
        fixture.detectChanges();
        await fixture.whenStable();
    });

    it('should create', () => {
        expect(component).toBeTruthy();
    });

    it('should render METAR values and sorted ceilings without changing the supplied weather', async () => {
        const latestWeather: AirportCurrentMetar = {
            rawMetar: 'EHAM 051255Z 24012KT 9999 FEW020 BKN040 08/04 Q1016',
            issuedAt: '2026-12-05T12:55:00Z',
            isAuto: false,
            isCavok: false,
            isCorrected: false,
            noCloudsDetected: false,
            windDirection: 240,
            windSpeedKnots: 12,
            temperatureCelsius: 8,
            dewpointCelsius: 4,
            visibilityMeters: 10000,
            altimeterValue: 1016,
            ceilings: [
                { type: CeilingType.Broken, height: 4000 },
                { type: CeilingType.Few, height: 2000 },
            ],
        };
        fixture.componentRef.setInput('airportDetails', {
            icao: 'EHAM',
            meteoCondition: MeteoCondition.None,
            lastUpdated: new Date(),
            latestWeather,
        });
        fixture.detectChanges();
        await fixture.whenStable();

        const element: HTMLElement = fixture.nativeElement;
        const values = Array.from(element.querySelectorAll('.value'), (value) =>
            value.textContent?.trim().replace(/\s+/g, ' '),
        );
        expect(values).toEqual([
            '12:55z',
            '8 °C',
            '4 °C',
            '240° / 12 kt',
            'Greater than 10km',
            '1016 hPA',
        ]);
        const ceilings = Array.from(element.querySelectorAll('.ceiling-row'), (row) =>
            Array.from(row.querySelectorAll('span'), (span) => span.textContent?.trim()),
        );
        expect(ceilings).toEqual([
            ['FEW', '2,000 ft'],
            ['BKN', '4,000 ft'],
        ]);
        expect(latestWeather.ceilings.map((ceiling) => ceiling.type)).toEqual([
            CeilingType.Broken,
            CeilingType.Few,
        ]);
    });

    it('should switch away from METAR and restore it when METAR is selected again', async () => {
        const element: HTMLElement = fixture.nativeElement;
        const buttons = element.querySelectorAll<HTMLButtonElement>('mat-button-toggle button');
        expect(element.querySelector('app-decoded-metar')).not.toBeNull();

        buttons[1].click();
        fixture.detectChanges();
        await fixture.whenStable();

        expect(element.querySelector('app-decoded-metar')).toBeNull();
        expect(element.textContent).toContain('Decoded TAF view is not implemented yet.');

        buttons[0].click();
        fixture.detectChanges();
        await fixture.whenStable();

        expect(element.querySelector('app-decoded-metar')).not.toBeNull();
        expect(element.textContent).not.toContain('Decoded TAF view is not implemented yet.');
    });
});
