# JorgeEngineer: Jorge, the Duplicant of the Mysterious Hermit story trait, joins knowing Mechatronics Engineering, and
# the Charismatic trait works in conversations as its description says. Without the feature Jorge joins without the
# skill, and only greetings in passing count for Charismatic.
@option:JorgeEngineer
Feature: Jorge the engineer

  Background:
    Given a lab

  Scenario: Jorge knows Mechatronics Engineering on arrival
    Given Jorge has joined the colony in the lab
    Then the Duplicant has learned "Mechatronics Engineering"

  @timeout:900
  Scenario: A chat with a Charismatic Duplicant leaves both in a pleasant conversation
    Given a Charismatic Duplicant and another Duplicant in the lab, free to chat
    When the two Duplicants chat
    Then the chat was a pleasant conversation for both
