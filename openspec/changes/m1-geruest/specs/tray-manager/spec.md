# Spec Delta

## Purpose

Der Tray-Manager `OutlookMcpManager.exe` ist der Einstieg für den Benutzer: Tray-Icon, Fenster und zentrale Stelle für verbundene Clients, Freigaben und Protokoll.

## ADDED Requirements

### Requirement: Eine Instanz pro Benutzer

Pro Benutzer SHALL höchstens eine Instanz des Managers laufen. Eine weitere Instanz SHALL sich sofort beenden.

#### Scenario: Zweiter Start
- **WHEN** der Manager läuft und `OutlookMcpManager.exe` erneut gestartet wird
- **THEN** beendet sich der zweite Prozess sofort mit Code 0 und der erste läuft weiter

### Requirement: Tray-Icon und Menü

Der Manager SHALL ein Tray-Icon zeigen. Ein Doppelklick SHALL das Fenster öffnen. Das Menü SHALL mindestens eine Statuszeile, «Einstellungen öffnen» und «Beenden» enthalten (vollständiges Menü laut UI-Vorlage ab Meilenstein 4).

#### Scenario: Fenster über das Tray öffnen
- **WHEN** der Benutzer doppelt auf das Tray-Icon klickt
- **THEN** öffnet sich das Fenster «Outlook MCP Manager»

### Requirement: Fenster schliessen = in den Tray

Schliesst der Benutzer das Fenster, SHALL es nur ausgeblendet werden; Manager und Pipe laufen weiter. Nur «Beenden» SHALL den Manager beenden.

#### Scenario: Fenster schliessen
- **WHEN** der Benutzer das Fenster schliesst
- **THEN** läuft der Manager weiter und das Fenster lässt sich über das Tray wieder öffnen

### Requirement: Verbundene Clients anzeigen

Der Manager SHALL die verbundenen Serverprozesse mit Client-Name anzeigen: im Tooltip als Anzahl, auf der Übersicht als Liste. Endet ein Serverprozess, SHALL er aus der Anzeige verschwinden.

#### Scenario: Client verbindet und trennt
- **WHEN** ein Serverprozess `hello` sendet und später endet
- **THEN** erscheint der Client in der Übersicht und verschwindet nach dem Ende wieder

### Requirement: Oberfläche nach Vorlage

Das Fenster SHALL die Navigation der UI-Vorlage zeigen (Übersicht, Konten, MCP-Clients, Tools & Rechte, Protokoll, Einstellungen), dem Windows-Hell/Dunkel-Modus folgen und alle Texte aus Ressourcen in Deutsch und Englisch beziehen.

#### Scenario: Navigation
- **WHEN** das Fenster geöffnet ist
- **THEN** zeigt die Navigation die sechs Seiten in der Reihenfolge der UI-Vorlage
