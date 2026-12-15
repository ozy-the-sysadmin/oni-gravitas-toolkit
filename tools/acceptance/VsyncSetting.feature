# VsyncSetting: a Vertical Sync row in the game's Graphics options, under Low Resolution Textures; a click switches
# vertical sync at once, without Apply. Without the feature the Graphics options have no such row.
@option:VsyncSetting
Feature: Vertical sync setting

  Scenario: The Vertical Sync row applies at once
    When the player clicks Vertical Sync in the Graphics options
    Then vertical sync has switched without pressing Apply
