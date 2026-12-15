# SpacePoiInfo (Spaced Out): a space point of interest's details add its maximum mass, refill rate and time until full
# (or empty, while rockets drill it) to the game's "Point of Interest" section. Without the feature the section shows
# only the mass left and each element's share.
#
# Uses a harvestable point of interest revealed on the starmap, or reveals the one nearest the colony as a telescope
# would; the starmap's fog is put back after.
@option:SpacePoiInfo
Feature: Space POI info

  Scenario: A space POI's details show its maximum mass, refill rate and time until full
    Given a revealed space POI with resources to harvest
    When the player selects the space POI on the starmap
    Then the space POI's details show its maximum mass, refill rate and time until full
