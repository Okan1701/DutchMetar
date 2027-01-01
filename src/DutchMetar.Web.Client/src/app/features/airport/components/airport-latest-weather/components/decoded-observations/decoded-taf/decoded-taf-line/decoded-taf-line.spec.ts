import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Clipboard } from '@angular/cdk/clipboard';
import { MatSnackBar } from '@angular/material/snack-bar';
import { CeilingType } from '../../../../../../../../shared/enums/ceiling-type';
import { TafForecastType } from '../../../../../../../../shared/enums/taf-forecast-type';
import { AirportForecastDetail } from '../../../../../../../../shared/models/airport/airport-forecast-detail';
import { DecodedTafLine } from './decoded-taf-line';

describe('DecodedTafLine', () => {
    let component: DecodedTafLine;
    let fixture: ComponentFixture<DecodedTafLine>;
    let element: HTMLElement;
    let clipboard: { copy: ReturnType<typeof vi.fn> };
    let snackBar: { open: ReturnType<typeof vi.fn> };

    const forecast: AirportForecastDetail = {
        isHeaderSegment: false,
        forecastType: TafForecastType.Tempo,
        probabilityPercent: 30,
        validFrom: '2026-12-12T12:30:00Z',
        validTo: '2026-12-12T16:45:00Z',
        isCavok: false,
        noCloudsDetected: false,
        windDirection: 240,
        windSpeedKnots: 15,
        visibilityMeters: 8000,
        weatherTokens: '-RA',
        ceilings: [
            { type: CeilingType.Overcast, height: 4000, isCumulonimbus: false },
            { type: CeilingType.Broken, height: 2000, isCumulonimbus: false },
        ],
    };

    beforeEach(async () => {
        clipboard = { copy: vi.fn().mockReturnValue(true) };
        snackBar = { open: vi.fn() };

        await TestBed.configureTestingModule({
            imports: [DecodedTafLine],
            providers: [
                { provide: Clipboard, useValue: clipboard },
                { provide: MatSnackBar, useValue: snackBar },
            ],
        }).compileComponents();

        fixture = TestBed.createComponent(DecodedTafLine);
        component = fixture.componentInstance;
        element = fixture.nativeElement;
        fixture.componentRef.setInput('taf', forecast);
        fixture.detectChanges();
    });

    it('should create', () => {
        expect(component).toBeTruthy();
    });

    it('copies the visible line and confirms the action', () => {
        element.querySelector<HTMLButtonElement>('.line')?.click();

        expect(clipboard.copy).toHaveBeenCalledWith(
            'PROB 30 TEMPO 12:30z - 16:45z · 240° / 15 kt · 8,000 m · BKN 2,000 ft; OVC 4,000 ft · -RA',
        );
        expect(snackBar.open).toHaveBeenCalledWith('Value copied to clipboard!', undefined, {
            duration: 2000,
        });
    });

    it('shows an error toast when copying fails', () => {
        clipboard.copy.mockReturnValue(false);

        element.querySelector<HTMLButtonElement>('.line')?.click();

        expect(snackBar.open).toHaveBeenCalledWith(
            'Could not copy to clipboard.',
            undefined,
            { duration: 2000 },
        );
    });

    it('renders the forecast as one line with inline probability and trend badges', () => {
        expect(element.querySelector('.line')?.textContent?.replace(/\s+/g, ' ').trim()).toBe(
            'PROB 30 TEMPO 12:30z - 16:45z · 240° / 15 kt · 8,000 m · BKN 2,000 ft; OVC 4,000 ft · -RA',
        );
        expect(element.querySelectorAll('.badge')).toHaveLength(2);
        expect(element.querySelector('.probability-30')).not.toBeNull();
        expect(element.querySelector('.trend-badge')?.textContent?.replace(/\s+/g, ' ').trim()).toBe(
            'TEMPO 12:30z - 16:45z',
        );
        expect(element.querySelector('.weather-tokens')?.textContent?.trim()).toBe('-RA');
    });

    it('renders BECMG with its validity range in the same badge', () => {
        fixture.componentRef.setInput('taf', {
            ...forecast,
            forecastType: TafForecastType.Becoming,
            probabilityPercent: undefined,
        });
        fixture.detectChanges();

        expect(element.querySelector('.trend-badge')?.textContent?.replace(/\s+/g, ' ').trim()).toBe(
            'BECMG 12:30z - 16:45z',
        );
    });

    it('omits a null probability and shows the maximum visibility and cloud indicators', () => {
        fixture.componentRef.setInput('taf', {
            ...forecast,
            forecastType: TafForecastType.None,
            probabilityPercent: null,
            validFrom: undefined,
            windDirection: undefined,
            windSpeedKnots: undefined,
            visibilityMeters: 10000,
            weatherTokens: undefined,
            ceilings: [],
            isCavok: false,
            noCloudsDetected: true,
        });
        fixture.detectChanges();

        expect(element.querySelector('.line')?.textContent?.replace(/\s+/g, ' ').trim()).toBe(
            '16:45z · Greater than 10km · No clouds detected',
        );
        expect(element.querySelector('.trend-badge')?.textContent?.trim()).toBe('16:45z');
    });

    it('uses the orange probability style for PROB 40', () => {
        fixture.componentRef.setInput('taf', {
            ...forecast,
            probabilityPercent: 40,
        });
        fixture.detectChanges();

        expect(element.querySelector('.probability-40')?.textContent?.trim()).toBe('PROB 40');
    });

    it('shows validity times in a badge when there is no trend marker', () => {
        fixture.componentRef.setInput('taf', {
            ...forecast,
            forecastType: TafForecastType.None,
            probabilityPercent: undefined,
            windDirection: undefined,
            windSpeedKnots: undefined,
            visibilityMeters: undefined,
            weatherTokens: undefined,
            ceilings: [],
            isCavok: true,
        });
        fixture.detectChanges();

        expect(element.querySelector('.line')?.textContent?.replace(/\s+/g, ' ').trim()).toBe(
            '12:30z - 16:45z · CAVOK',
        );
        expect(element.querySelector('.trend-badge')?.textContent?.replace(/\s+/g, ' ').trim()).toBe(
            '12:30z - 16:45z',
        );
        expect(element.querySelector('.line')?.firstElementChild).toBe(element.querySelector('.badges'));
    });
});
