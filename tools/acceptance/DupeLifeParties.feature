# DupeLife, planned events: the player plans a party in a Recreation Room from the Colony life screen; a party cake is
# baked there from Mush Bars and lit when the guests come on their break. Without the feature there is no Colony life
# screen, no cake and no party.
@option:DupeLife @timeout:1200
Feature: Dupe Life: parties

  Scenario: A party planned for today is baked and held
    Given a Recreation Room lab with 40 Mush Bars
    And two Duplicants in the lab
    And the two Duplicants are friends
    When the player plans a party in the lab for today from the Colony life screen
    Then a party cake appears in the lab within 30 seconds
    And the cake is baked within 8 minutes
    When the two Duplicants have a break
    Then both Duplicants come to the party within 5 minutes
    And both Duplicants went to a party today
