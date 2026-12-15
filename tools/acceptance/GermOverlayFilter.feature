# GermOverlayFilter: in the germ overlay, clicking a germ type in the legend hides that type on cells, buildings, items
# and pipes. Without the feature, the legend rows do nothing and every germ type is drawn.
@option:GermOverlayFilter
Feature: Germ overlay filter

  Scenario: Clicking a germ type in the overlay legend hides it
    Given a lab
    And the air in the middle of the lab carries 1000000 "Slimelung" germs
    When the player clicks "Slimelung" in the germ overlay's legend
    Then the germ overlay draws no "Slimelung" germs in the lab
