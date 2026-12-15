# ReplacePowerBridges: a power bridge or joint plate built over another, its connectors in the same cells, replaces it
# as a tile replaces a tile. Without the feature the old bridge blocks the place and nothing is built.
@option:ReplacePowerBridges
Feature: Replace power bridges

  Scenario: A Conductive Wire Bridge built over a Wire Bridge replaces it
    Given a lab
    And sandbox mode is on with Instant Build
    And a finished Wire Bridge in the lab
    When the player places a Conductive Wire Bridge over the Wire Bridge
    Then a Conductive Wire Bridge stands where the Wire Bridge was
