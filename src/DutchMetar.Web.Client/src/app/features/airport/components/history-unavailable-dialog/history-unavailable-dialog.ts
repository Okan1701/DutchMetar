import { Component } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { MatDialogModule } from '@angular/material/dialog';

@Component({
    selector: 'app-history-unavailable-dialog',
    imports: [MatButton, MatDialogModule],
    templateUrl: './history-unavailable-dialog.html',
})
export class HistoryUnavailableDialog {}